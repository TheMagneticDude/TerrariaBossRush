using System.Globalization;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using BossRush.Online;

namespace BossRushRelay;

internal sealed class RelayService : IDisposable
{
    private readonly LobbyRooms _rooms;
    private readonly byte[] _key;
    private readonly ILogger<RelayService> _log;
    private readonly CancellationToken _stopping;
    private readonly RateLimiter _connections = Limit(100, TimeSpan.FromMinutes(1));
    private readonly RateLimiter _active = new ConcurrencyLimiter(new() { PermitLimit = 64 });
    private readonly RateLimiter _creates = Limit(40, TimeSpan.FromMinutes(1));
    // Every join request spends a permit, including failed guesses.
    private readonly RateLimiter _joins = Limit(60, TimeSpan.FromMinutes(1));

    public RelayService(IConfiguration config, ILogger<RelayService> log, IHostApplicationLifetime lifetime)
    {
        _rooms = new LobbyRooms(Math.Clamp(config.GetValue("Relay:MaxRooms", 20), 1, 30));
        var key = config["Relay:PlaytestKey"];
        _key = string.IsNullOrEmpty(key) ? null : Hash(key);
        _log = log;
        _stopping = lifetime.ApplicationStopping;
    }

    public async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var upgrade = _connections.AttemptAcquire();
        using var active = _active.AttemptAcquire();
        if (!upgrade.IsAcquired || !active.IsAcquired)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return;
        }

        if (_key != null && !CryptographicOperations.FixedTimeEquals(
            _key, Hash(context.Request.Headers["X-BossRush-Key"].ToString())))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        if (!context.WebSockets.WebSocketRequestedProtocols.Contains(RelayProtocol.Version))
        {
            context.Response.StatusCode = StatusCodes.Status426UpgradeRequired;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync(RelayProtocol.Version);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, _stopping);
        var peer = new RelayPeer();
        Task read = ReceiveAsync(socket, peer, lifetime.Token);
        Task write = peer.SendAsync(socket, lifetime.Token);
        try
        {
            if (await Task.WhenAny(read, write) == read)
            {
                await read;
                peer.Complete();
                await write;
            }
            else
            {
                await write;
            }

            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using var close = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                if (read.IsCompleted)
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, close.Token);
                else
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty, close.Token);
                    await read.WaitAsync(close.Token);
                }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or IOException)
        {
            _log.LogDebug("WebSocket session ended: {Reason}", ex.GetType().Name);
        }
        finally
        {
            lifetime.Cancel();
            if (socket.State is not WebSocketState.Closed)
                socket.Abort();
            try
            {
                await Task.WhenAll(read, write);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or IOException)
            {
                // Both pumps have stopped; the room is released by the receiver.
            }
        }
    }

    private async Task ReceiveAsync(WebSocket socket, RelayPeer peer, CancellationToken token)
    {
        LobbyRooms.Room room = null;
        var buffer = new byte[RelayProtocol.MaxMessageBytes + 1];
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            string command = await RelayProtocol.ReadAsync(socket, buffer, deadline.Token);
            if (command == null)
                return;
            if (command == "HOST")
            {
                using var lease = _creates.AttemptAcquire();
                if (lease.IsAcquired)
                    room = _rooms.Create(peer);
                if (room == null)
                {
                    peer.Control(lease.IsAcquired ? "ERROR CAPACITY" : "ERROR RATE");
                    return;
                }
            }
            else if (command.StartsWith("JOIN ", StringComparison.Ordinal))
            {
                using var lease = _joins.AttemptAcquire();
                string code = command[5..].ToUpperInvariant();
                if (!lease.IsAcquired || !RelayProtocol.IsCode(code))
                {
                    peer.Control(lease.IsAcquired ? "ERROR INVALID_CODE" : "ERROR RATE");
                    return;
                }
                (room, string error) = _rooms.Join(code, peer);
                if (error != null)
                {
                    peer.Control("ERROR " + error);
                    return;
                }
            }
            else
            {
                peer.Control("ERROR MALFORMED");
                return;
            }

            using var messages = Limit(65, TimeSpan.FromSeconds(1));
            long waitingSince = Stopwatch.GetTimestamp();
            long? firstSample = null;
            long firstArrival = 0;
            while (!token.IsCancellationRequested)
            {
                deadline.CancelAfter(RelayProtocol.IdleTimeout);
                var message = await RelayProtocol.ReadAsync(socket, buffer, deadline.Token);
                if (message == null)
                    return;

                using var lease = messages.AttemptAcquire();
                if (!lease.IsAcquired)
                {
                    peer.Control("ERROR RATE");
                    return;
                }
                if (Stopwatch.GetElapsedTime(waitingSince) >= TimeSpan.FromMinutes(10) && _rooms.IsWaiting(room))
                {
                    peer.Control("ERROR EXPIRED");
                    return;
                }

                if (message == "PING")
                    peer.Control("PONG");
                else if (IsSnapshot(message, out long? sample))
                {
                    if (sample is long ticks)
                    {
                        if (firstSample == null)
                        {
                            firstSample = ticks;
                            firstArrival = Stopwatch.GetTimestamp();
                        }
                        if (ticks < firstSample ||
                            ticks - firstSample > (Stopwatch.GetElapsedTime(firstArrival) + TimeSpan.FromSeconds(5)).Ticks)
                        {
                            peer.Control("ERROR MALFORMED");
                            return;
                        }
                    }
                    _rooms.Forward(room, peer, message);
                }
                else
                {
                    peer.Control("ERROR MALFORMED");
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            peer.Control("ERROR TIMEOUT");
        }
        catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException)
        {
            peer.Control("ERROR MALFORMED");
        }
        finally
        {
            if (room != null)
                _rooms.Leave(room, peer);
        }
    }

    private static bool IsSnapshot(string message, out long? sample)
    {
        sample = null;
        if (message == "position")
            return true;
        var parts = message.Split(' ');
        if (parts.Length == 6 && parts[0] == "position" &&
            float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) && float.IsFinite(x) &&
            float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) && float.IsFinite(y) &&
            Math.Abs(x) <= 1_000_000 && Math.Abs(y) <= 1_000_000 &&
            parts[3] is "Idle" or "Walk" or "Jump" or "Fall" or "UseItem" &&
            parts[4] is "0" or "1" &&
            long.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks) &&
            ticks <= TimeSpan.FromDays(30).Ticks)
        {
            sample = ticks;
            return true;
        }
        return false;
    }

    private static RateLimiter Limit(int permits, TimeSpan window) =>
        new FixedWindowRateLimiter(new() { PermitLimit = permits, Window = window, AutoReplenishment = true });

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    public void Dispose()
    {
        _connections.Dispose();
        _active.Dispose();
        _creates.Dispose();
        _joins.Dispose();
    }
}
