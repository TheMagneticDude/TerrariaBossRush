using System;
using BossRush.Online;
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
        CoopRole Role, CancellationTokenSource Cancellation, Task Connection, Task Handshake, ISnapshotExchange Exchange, OnlineLobby Lobby = null);

    private sealed class OnlineLobby
    {
        public string Code;
    }

    public CoopRole? Role { get; private set; }
    public bool IsOnline => _attempt?.Lobby != null;
    public string StatusText { get; private set; } = string.Empty;

    public void Host() => Start(CoopRole.Host, MultiplayerMode.Coop);
    public void Join(string hostAddress = null)
    {
        Start(CoopRole.Guest, MultiplayerMode.Coop, hostAddress: hostAddress?.Trim());
    }
    public void JoinLan(string input)
    {
        if (_attempt != null)
            return;

        string code = input?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!LanLobby.IsCode(code))
        {
            StatusText = "Enter the six-character lobby code.";
            return;
        }

        Start(CoopRole.Guest, MultiplayerMode.Coop, lobbyCode: code);
    }

    public void HostOnline() => StartOnline(null);

    public void JoinOnline(string input)
    {
        if (_attempt != null)
            return;

        string code = input?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!RelayProtocol.IsCode(code))
        {
            StatusText = "Enter a valid six-character lobby code.";
            return;
        }

        StartOnline(code);
    }

    private void StartOnline(string code)
    {
        if (_attempt != null)
            return;

        StatusText = code == null ? "Creating online lobby..." : $"Joining online lobby {code}...";
        var cancellation = new CancellationTokenSource();
        var handshake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var positions = new CoopPositions();
        var lobby = new OnlineLobby();
        Task connection = Task.Run(() => OnlineCoopClient.RunAsync(code, positions,
            value => Volatile.Write(ref lobby.Code, value), handshake, cancellation.Token));
        _attempt = new ConnectionAttempt(code == null ? CoopRole.Host : CoopRole.Guest,
            cancellation, connection, handshake.Task, positions, lobby);
    }

    public void HostRace(string username) => Start(CoopRole.Host, MultiplayerMode.Versus, username);
    public void JoinRace(string username) => Start(CoopRole.Guest, MultiplayerMode.Versus, username);

    private void Start(CoopRole role, MultiplayerMode mode,
        string username = null, string hostAddress = null, string lobbyCode = null)
    {
        if (_attempt != null)
        {
            return;
        }

        bool isVersus = mode == MultiplayerMode.Versus;
        int port = isVersus ? 5051 : 5050;
        if (string.IsNullOrWhiteSpace(hostAddress))
            hostAddress = IPAddress.Loopback.ToString();

        if (role == CoopRole.Host && !isVersus)
            lobbyCode = LanLobby.CreateCode();

        StatusText = role == CoopRole.Host
            ? lobbyCode == null ? $"Waiting for a guest on port {port}..." : $"LAN code: {lobbyCode}  |  Waiting for a guest..."
            : lobbyCode == null ? $"Connecting to {hostAddress}:{port}..." : $"Looking for lobby {lobbyCode}...";
        var cancellation = new CancellationTokenSource();
        var handshake = new TaskCompletionSource();
        ISnapshotExchange exchange = isVersus
            ? new RaceSnapshotExchange(username)
            : new CoopPositions();
        void OnConnected() => handshake.TrySetResult();
        Task connection = role == CoopRole.Host
            ? _host.RunAsync(OnConnected, isVersus ? IPAddress.Loopback : IPAddress.Any, port, exchange, cancellation.Token, lobbyCode)
            : ConnectGuestAsync(OnConnected, hostAddress, port, exchange, lobbyCode, cancellation.Token);
        _attempt = new ConnectionAttempt(role, cancellation, connection, handshake.Task, exchange);
        if (!connection.IsCompleted)
        {
            Console.WriteLine(StatusText);
        }
    }

    private async Task ConnectGuestAsync(Action onConnected, string hostAddress, int port,
        ISnapshotExchange exchange, string lobbyCode, CancellationToken cancellationToken)
    {
        if (lobbyCode != null)
            hostAddress = await LanLobby.FindHostAsync(lobbyCode, cancellationToken).ConfigureAwait(false);

        await _client.RunAsync(onConnected, hostAddress, port, exchange, cancellationToken).ConfigureAwait(false);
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
                StatusText = attempt.Connection.Exception?.GetBaseException() is OnlineCoopException onlineError ? onlineError.Message :
                    Role.HasValue ? "Peer disconnected." :
                    attempt.Lobby != null ? "The online relay disconnected. Try again." :
                    attempt.Connection.Exception?.GetBaseException() is TimeoutException timeout ? timeout.Message :
                    attempt.Role == CoopRole.Host ? "Could not host. Try again." : "Could not connect. Try again.";
            }

            Role = null;
            attempt.Cancellation.Dispose();
            _attempt = null;
            return;
        }

        if (Role == null && !attempt.Cancellation.IsCancellationRequested &&
            attempt.Lobby is { } lobby && Volatile.Read(ref lobby.Code) is { } onlineCode)
        {
            StatusText = $"Online code: {onlineCode}  |  Waiting for a guest...";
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
