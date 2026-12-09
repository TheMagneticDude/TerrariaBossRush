using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal static class TcpSession
{
    public static async Task HostAsync(Action onConnected, IPAddress bindAddress, int port,
        ISnapshotExchange exchange, CancellationToken cancellationToken, string lobbyCode = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var listener = new TcpListener(bindAddress, port);

        try
        {
            listener.Start();

            using TcpClient guest = await AcceptGuestAsync(listener, lobbyCode, cancellationToken).ConfigureAwait(false);
            guest.NoDelay = true;
            using NetworkStream stream = guest.GetStream();
            using var reader = new StreamReader(stream, leaveOpen: true);
            using var writer = new StreamWriter(stream, leaveOpen: true);

            var (hello, welcome) = GetHandshake(exchange);
            var message = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (message is null)
            {
                Console.WriteLine("The client disconnected before sending a message.");
                return;
            }

            if (message != hello)
                throw new IOException("The guest is using an incompatible game version.");

            Console.WriteLine($"Client sent: {message}");
            await writer.WriteLineAsync(welcome.AsMemory(), cancellationToken).ConfigureAwait(false);
            await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            onConnected();

            while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is string request)
            {
                if (request == "ping")
                {
                    Console.WriteLine("Client sent: ping");
                    await writer.WriteLineAsync("pong".AsMemory(), cancellationToken).ConfigureAwait(false);
                    await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                    continue;
                }

                exchange.Receive(request);
                await exchange.WriteLocalAsync(writer, cancellationToken).ConfigureAwait(false);
            }

            Console.WriteLine("Guest disconnected.");
        }
        finally
        {
            listener.Stop();
        }
    }

    public static async Task JoinAsync(Action onConnected, string hostAddress, int port,
        ISnapshotExchange exchange, CancellationToken cancellationToken)
    {
        using var client = new TcpClient { NoDelay = true };
        await client.ConnectAsync(hostAddress, port, cancellationToken).ConfigureAwait(false);

        using NetworkStream stream = client.GetStream();
        using var reader = new StreamReader(stream, leaveOpen: true);
        using var writer = new StreamWriter(stream, leaveOpen: true);

        var (hello, welcome) = GetHandshake(exchange);
        await writer.WriteLineAsync(hello.AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);

        var reply = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        if (reply is null)
        {
            throw new IOException("The host disconnected before replying.");
        }

        if (reply != welcome)
        {
            throw new IOException("The host sent an unexpected reply.");
        }

        Console.WriteLine($"Server replied: {reply}");
        onConnected();

        await writer.WriteLineAsync("ping".AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);

        var pong = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        if (pong != "pong")
        {
            throw new IOException("The host did not reply with pong.");
        }

        Console.WriteLine("Server replied: pong");
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            await exchange.WriteLocalAsync(writer, cancellationToken).ConfigureAwait(false);
            var message = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (message is null)
            {
                break;
            }

            exchange.Receive(message);
        }

        Console.WriteLine("Host disconnected.");
    }

    private static (string Hello, string Welcome) GetHandshake(ISnapshotExchange exchange) =>
        exchange is CoopExchange ? ("coop-v2", "welcome-coop-v2") : ("hello", "welcome");

    private static async Task<TcpClient> AcceptGuestAsync(
        TcpListener listener, string lobbyCode, CancellationToken cancellationToken)
    {
        if (lobbyCode == null)
            return await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);

        using var discovery = new UdpClient(LanLobby.DiscoveryPort);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task advertise = LanLobby.AdvertiseAsync(discovery, lobbyCode, waiting.Token);
        try
        {
            return await listener.AcceptTcpClientAsync(waiting.Token).ConfigureAwait(false);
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
            catch (SocketException exception)
            {
                Console.WriteLine($"LAN discovery: {exception.Message}");
            }
        }
    }
}
