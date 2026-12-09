using System;
using BossRush.Online;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal enum MultiplayerRole
{
    Host,
    Guest
}

internal enum MultiplayerMode { Coop, Versus }

internal sealed class MultiplayerSession : IDisposable
{
    private ConnectionAttempt _attempt;

    private sealed record ConnectionAttempt(
        MultiplayerRole Role, CancellationTokenSource Cancellation, Task Connection, Task Handshake, ISnapshotExchange Exchange, OnlineLobby Lobby = null);

    private sealed class OnlineLobby
    {
        public string Code;
    }

    public MultiplayerRole? Role { get; private set; }
    public string StatusText { get; private set; } = string.Empty;

    public void HostLan() => Start(MultiplayerRole.Host, MultiplayerMode.Coop);
    public void JoinLan(string input) => JoinLan(input, MultiplayerMode.Coop);

    private void JoinLan(string input, MultiplayerMode mode, string username = null)
    {
        if (_attempt != null)
            return;

        string code = input?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!LanLobby.IsCode(code))
        {
            StatusText = "Enter the six-character lobby code.";
            return;
        }

        Start(MultiplayerRole.Guest, mode, username, code);
    }

    public void HostOnline() => StartOnline(null);

    public void JoinOnline(string input) => JoinOnline(input, null);
    public void HostOnlineRace(string username) => StartOnline(null, username);
    public void JoinOnlineRace(string username, string code) => JoinOnline(code, username);

    private void JoinOnline(string input, string username)
    {
        if (_attempt != null)
            return;

        string code = input?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!RelayProtocol.IsCode(code))
        {
            StatusText = "Enter a valid six-character lobby code.";
            return;
        }

        StartOnline(code, username);
    }

    private void StartOnline(string code, string username = null)
    {
        if (_attempt != null)
            return;

        StatusText = code == null ? "Creating online lobby..." : $"Joining online lobby {code}...";
        var cancellation = new CancellationTokenSource();
        var handshake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var role = code == null ? MultiplayerRole.Host : MultiplayerRole.Guest;
        ISnapshotExchange exchange = username == null ? new CoopExchange(role) : new RaceSnapshotExchange(username);
        var lobby = new OnlineLobby();
        Task connection = Task.Run(() => OnlineClient.RunAsync(code, exchange,
            value => Volatile.Write(ref lobby.Code, value), handshake, cancellation.Token));
        _attempt = new ConnectionAttempt(role, cancellation, connection, handshake.Task, exchange, lobby);
    }

    public void HostRace(string username) => Start(MultiplayerRole.Host, MultiplayerMode.Versus, username);
    public void JoinRace(string username, string code) => JoinLan(code, MultiplayerMode.Versus, username);

    private void Start(MultiplayerRole role, MultiplayerMode mode,
        string username = null, string lobbyCode = null)
    {
        if (_attempt != null)
        {
            return;
        }

        bool isVersus = mode == MultiplayerMode.Versus;
        int port = isVersus ? 5051 : 5050;
        int discoveryPort = isVersus ? LanLobby.RaceDiscoveryPort : LanLobby.CoopDiscoveryPort;

        if (role == MultiplayerRole.Host)
            lobbyCode = LanLobby.CreateCode();

        StatusText = role == MultiplayerRole.Host
            ? $"LAN code: {lobbyCode}  |  Waiting for a guest..."
            : $"Looking for lobby {lobbyCode}...";
        var cancellation = new CancellationTokenSource();
        var handshake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ISnapshotExchange exchange = isVersus
            ? new RaceSnapshotExchange(username)
            : new CoopExchange(role);
        void OnConnected() => handshake.TrySetResult();
        Task connection = role == MultiplayerRole.Host
            ? TcpSession.HostAsync(OnConnected, port, discoveryPort, exchange, cancellation.Token, lobbyCode)
            : ConnectGuestAsync(OnConnected, port, discoveryPort, exchange, lobbyCode, cancellation.Token);
        _attempt = new ConnectionAttempt(role, cancellation, connection, handshake.Task, exchange);
        if (!connection.IsCompleted)
        {
            Console.WriteLine(StatusText);
        }
    }

    private async Task ConnectGuestAsync(Action onConnected, int port, int discoveryPort,
        ISnapshotExchange exchange, string lobbyCode, CancellationToken cancellationToken)
    {
        string hostAddress = await LanLobby.FindHostAsync(lobbyCode, discoveryPort, cancellationToken)
            .ConfigureAwait(false);

        await TcpSession.JoinAsync(onConnected, hostAddress, port, exchange, cancellationToken, lobbyCode)
            .ConfigureAwait(false);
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
                Console.WriteLine($"{ModeName(attempt)} {attempt.Role}: {attempt.Connection.Exception.GetBaseException().Message}");
            }

            if (!attempt.Cancellation.IsCancellationRequested)
            {
                StatusText = attempt.Connection.Exception?.GetBaseException() switch
                {
                    OnlineRelayException onlineError => onlineError.Message,
                    LanConnectionException lanError => lanError.Message,
                    TimeoutException timeout => timeout.Message,
                    _ =>
                    Role.HasValue ? "Peer disconnected." :
                    attempt.Lobby != null ? "The online relay disconnected. Try again." :
                    attempt.Role == MultiplayerRole.Host ? "Could not host the LAN lobby. Try again." :
                    "Could not connect over LAN. Check that both players are on the same network."
                };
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
            Console.WriteLine($"{ModeName(attempt)} connected as {Role}.");
        }
    }

    private static string ModeName(ConnectionAttempt attempt) =>
        attempt.Exchange is RaceSnapshotExchange ? "VS" : "Co-op";

    public CoopExchange Coop => _attempt?.Exchange as CoopExchange;
    private RaceSnapshotExchange Race => _attempt?.Exchange as RaceSnapshotExchange;

    public RaceSnapshot LocalRace => Race?.Local;
    public RaceSnapshot RemoteRace => Race?.Remote;
    public long RaceClockOffset => Race?.ClockOffset ?? 0;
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
