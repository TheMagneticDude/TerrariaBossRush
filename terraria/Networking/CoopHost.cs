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
        ISnapshotExchange exchange, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var listener = new TcpListener(bindAddress, port);

        try
        {
            listener.Start();

            using TcpClient guest = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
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

            Console.WriteLine($"Client sent: {message}");
            await writer.WriteLineAsync("welcome".AsMemory(), cancellationToken).ConfigureAwait(false);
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
}
