using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal sealed class CoopHost
{
    public async Task RunAsync(Action onConnected, IPAddress bindAddress, int port,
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

            var message = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (message is null)
            {
                Console.WriteLine("The client disconnected before sending a message.");
                return;
            }

            string hello = exchange is CoopExchange ? "coop-v2" : "hello";
            if (message != hello)
                throw new IOException("The guest is using an incompatible game version.");

            Console.WriteLine($"Client sent: {message}");
            string welcome = exchange is CoopExchange ? "welcome-coop-v2" : "welcome";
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
