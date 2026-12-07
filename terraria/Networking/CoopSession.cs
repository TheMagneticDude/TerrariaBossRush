using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal enum CoopRole
{
    Host,
    Guest
}

internal enum MultiplayerMode { Coop, Versus }

internal sealed class CoopSession : IDisposable
{
    private readonly CoopHost _host = new();
    private readonly CoopClient _client = new();
    private ConnectionAttempt _attempt;

    private sealed record ConnectionAttempt(
        CoopRole Role, CancellationTokenSource Cancellation, Task Connection, Task Handshake, ISnapshotExchange Exchange);

    public CoopRole? Role { get; private set; }
    public string StatusText { get; private set; } = string.Empty;

    public void Host() => Start(CoopRole.Host, MultiplayerMode.Coop);
    public void Join(string hostAddress = null)
    {
        Start(CoopRole.Guest, MultiplayerMode.Coop, hostAddress: hostAddress?.Trim());
    }
    public void HostRace(string username) => Start(CoopRole.Host, MultiplayerMode.Versus, username);
    public void JoinRace(string username) => Start(CoopRole.Guest, MultiplayerMode.Versus, username);

    private void Start(CoopRole role, MultiplayerMode mode,
        string username = null, string hostAddress = null)
    {
        if (_attempt != null)
        {
            return;
        }

        bool isVersus = mode == MultiplayerMode.Versus;
        int port = isVersus ? 5051 : 5050;
        if (string.IsNullOrWhiteSpace(hostAddress))
            hostAddress = IPAddress.Loopback.ToString();

        StatusText = role == CoopRole.Host ? $"Waiting for a guest on port {port}..." :
            $"Connecting to {hostAddress}:{port}...";
        var cancellation = new CancellationTokenSource();
        var handshake = new TaskCompletionSource();
        ISnapshotExchange exchange = isVersus
            ? new RaceSnapshotExchange(username)
            : new CoopPositions();
        void OnConnected() => handshake.TrySetResult();
        Task connection = role == CoopRole.Host
            ? _host.RunAsync(OnConnected, isVersus ? IPAddress.Loopback : IPAddress.Any, port, exchange, cancellation.Token)
            : _client.RunAsync(OnConnected, hostAddress, port, exchange, cancellation.Token);
        _attempt = new ConnectionAttempt(role, cancellation, connection, handshake.Task, exchange);
        if (!connection.IsCompleted)
        {
            Console.WriteLine(StatusText);
        }
    }

    public void Update()
    {
        if (_attempt is not { } attempt)
        {
            return;
        }

        if (attempt.Connection.IsCompleted)
        {
            if (attempt.Connection.IsFaulted)
            {
                Console.WriteLine($"Co-op {attempt.Role}: {attempt.Connection.Exception.GetBaseException().Message}");
            }

            if (!attempt.Cancellation.IsCancellationRequested)
            {
                StatusText = Role.HasValue ? "Peer disconnected." :
                    attempt.Role == CoopRole.Host ? "Could not host. Try again." : "Could not connect. Try again.";
            }

            Role = null;
            attempt.Cancellation.Dispose();
            _attempt = null;
            return;
        }

        if (Role == null && !attempt.Cancellation.IsCancellationRequested && attempt.Handshake.IsCompletedSuccessfully)
        {
            Role = attempt.Role;
            StatusText = string.Empty;
            Console.WriteLine($"Co-op connected as {Role}.");
        }
    }

    private CoopPositions Positions => _attempt?.Exchange as CoopPositions;
    private RaceSnapshotExchange Race => _attempt?.Exchange as RaceSnapshotExchange;

    public void PublishPlayerSnapshot(CoopPositions.PlayerSnapshot snapshot) => Positions?.Publish(snapshot);

    public CoopPositions.PlayerSnapshot TakeRemoteSnapshot() => Positions?.TakeRemotePosition();

    public RaceSnapshot LocalRace => Race?.Local;
    public RaceSnapshot RemoteRace => Race?.Remote;
    public void PublishRace(RaceSnapshot snapshot) => Race?.Publish(snapshot);

    public void Stop()
    {
        StatusText = string.Empty;
        Role = null;
        _attempt?.Cancellation.Cancel();
    }

    public void Dispose()
    {
        Stop();
        if (_attempt is { } attempt)
        {
            _attempt = null;
            _ = DisposeConnectionAsync(attempt.Connection, attempt.Cancellation);
        }
    }

    private static async Task DisposeConnectionAsync(Task connection, CancellationTokenSource cancellation)
    {
        try
        {
            await connection.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (exception is not OperationCanceledException)
            {
                Console.WriteLine($"Co-op shutdown: {exception.Message}");
            }
        }
        finally
        {
            cancellation.Dispose();
        }
    }
}
