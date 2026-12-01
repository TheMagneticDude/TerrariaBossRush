using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal sealed class CoopHost
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var listener = new TcpListener(IPAddress.Loopback, 5050);

        try
        {
            listener.Start();

            using TcpClient guest = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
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
        }
        finally
        {
            listener.Stop();
        }
    }
}
