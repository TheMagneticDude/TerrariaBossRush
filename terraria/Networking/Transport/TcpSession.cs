using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal sealed class LanConnectionException(string message) : IOException(message);

internal static class TcpSession
{
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CandidateTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(8);
    private const string VersionMismatch = "LAN game versions differ. Update both players to the same build.";

    public static async Task HostAsync(Action onConnected, int port, int discoveryPort,
        ISnapshotExchange exchange, CancellationToken cancellationToken, string lobbyCode)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var listener = new TcpListener(IPAddress.Any, port);

        try
        {
            listener.Start();
            using TcpClient guest = await AcceptGuestAsync(listener, exchange, lobbyCode, discoveryPort,
                cancellationToken).ConfigureAwait(false);
            listener.Stop();

            using NetworkStream stream = guest.GetStream();
            using var reader = new StreamReader(stream, leaveOpen: true);
            using var writer = new StreamWriter(stream, leaveOpen: true);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            try
            {
                deadline.CancelAfter(HandshakeTimeout);
                await WriteLineAsync(writer, "welcome", deadline.Token).ConfigureAwait(false);
                onConnected();

                while (true)
                {
                    deadline.CancelAfter(IdleTimeout);
                    string request = await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false);
                    if (request == null)
                        break;
                    if (request == "ping")
                    {
                        await WriteLineAsync(writer, RaceSnapshotExchange.ClockTicks.ToString(
                            CultureInfo.InvariantCulture), deadline.Token).ConfigureAwait(false);
                        continue;
                    }

                    exchange.Receive(request);
                    await exchange.WriteLocalAsync(writer, deadline.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("The LAN guest stopped responding.");
            }
        }
        finally
        {
            listener.Stop();
        }
    }

    public static async Task JoinAsync(Action onConnected, string hostAddress, int port,
        ISnapshotExchange exchange, CancellationToken cancellationToken, string lobbyCode)
    {
        using var client = new TcpClient { NoDelay = true };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(HandshakeTimeout);

        try
        {
            await client.ConnectAsync(hostAddress, port, deadline.Token).ConfigureAwait(false);
            using NetworkStream stream = client.GetStream();
            using var reader = new StreamReader(stream, leaveOpen: true);
            using var writer = new StreamWriter(stream, leaveOpen: true);

            await WriteLineAsync(writer, Hello(exchange) + lobbyCode, deadline.Token).ConfigureAwait(false);
            string reply = await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false);
            if (reply == "wrong-code")
                throw new LanConnectionException("The LAN lobby code changed. Check the host's current code.");
            if (reply == "wrong-version" || reply == null)
                throw new LanConnectionException(VersionMismatch);
            if (reply != "welcome")
                throw new LanConnectionException("The LAN host sent an unexpected reply.");

            if (exchange is RaceSnapshotExchange race)
            {
                long sent = RaceSnapshotExchange.ClockTicks;
                await WriteLineAsync(writer, "ping", deadline.Token).ConfigureAwait(false);
                string pong = await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false);
                long received = RaceSnapshotExchange.ClockTicks;
                if (!long.TryParse(pong, CultureInfo.InvariantCulture, out long hostClock) || hostClock < 0)
                    throw new LanConnectionException("Could not synchronize the LAN race clock.");
                race.SetHostClockOffset(hostClock - (sent + (received - sent) / 2));
            }

            onConnected();
            deadline.CancelAfter(IdleTimeout);
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
            while (await timer.WaitForNextTickAsync(deadline.Token).ConfigureAwait(false))
            {
                deadline.CancelAfter(IdleTimeout);
                await exchange.WriteLocalAsync(writer, deadline.Token).ConfigureAwait(false);
                var message = await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false);
                if (message == null)
                    break;
                exchange.Receive(message);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The LAN host stopped responding.");
        }
    }

    private static string Hello(ISnapshotExchange exchange) =>
        exchange is CoopExchange ? "coop-v3 " : "race-v3 ";

    private static async Task WriteLineAsync(StreamWriter writer, string message, CancellationToken token)
    {
        await writer.WriteLineAsync(message.AsMemory(), token).ConfigureAwait(false);
        await writer.FlushAsync(token).ConfigureAwait(false);
    }

    private static async Task<TcpClient> AcceptGuestAsync(TcpListener listener, ISnapshotExchange exchange,
        string lobbyCode, int discoveryPort, CancellationToken cancellationToken)
    {
        using var discovery = new UdpClient(discoveryPort);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task advertise = LanLobby.AdvertiseAsync(discovery, lobbyCode, waiting.Token);
        Task<TcpClient> accept = AcceptMatchingGuestAsync(listener, Hello(exchange), lobbyCode, waiting.Token);
        TcpClient guest = null;
        try
        {
            Task completed = await Task.WhenAny(accept, advertise).ConfigureAwait(false);
            await completed.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            guest = await accept.ConfigureAwait(false);
            return guest;
        }
        finally
        {
            waiting.Cancel();
            try
            {
                await advertise.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (waiting.IsCancellationRequested)
            {
            }
            catch
            {
                guest?.Dispose();
                throw;
            }
            finally
            {
                // If discovery failed, observe and clean up the competing accept.
                if (guest == null)
                {
                    try
                    {
                        (await accept.ConfigureAwait(false)).Dispose();
                    }
                    catch (OperationCanceledException) when (waiting.IsCancellationRequested)
                    {
                    }
                }
            }
        }
    }

    private static async Task<TcpClient> AcceptMatchingGuestAsync(TcpListener listener, string hello,
        string lobbyCode, CancellationToken cancellationToken)
    {
        while (true)
        {
            TcpClient guest = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            bool accepted = false;
            try
            {
                guest.NoDelay = true;
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                deadline.CancelAfter(CandidateTimeout);
                NetworkStream stream = guest.GetStream();
                using var reader = new StreamReader(stream, leaveOpen: true);
                string request = await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false);
                if (request == hello + lobbyCode)
                {
                    accepted = true;
                    return guest;
                }
                if (request != null)
                {
                    using var writer = new StreamWriter(stream, leaveOpen: true);
                    await WriteLineAsync(writer, request.StartsWith(hello, StringComparison.Ordinal)
                        ? "wrong-code" : "wrong-version", deadline.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
            }
            catch (IOException)
            {
                // Keep the lobby open when a candidate disconnects during the handshake.
            }
            finally
            {
                if (!accepted)
                    guest.Dispose();
            }
        }
    }
}
