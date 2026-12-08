using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal sealed class CoopClient
{
    public async Task RunAsync(Action onConnected, string hostAddress, int port,
        ISnapshotExchange exchange, CancellationToken cancellationToken)
    {
        using var client = new TcpClient { NoDelay = true };
        await client.ConnectAsync(hostAddress, port, cancellationToken).ConfigureAwait(false);

        using NetworkStream stream = client.GetStream();
        using var reader = new StreamReader(stream, leaveOpen: true);
        using var writer = new StreamWriter(stream, leaveOpen: true);

        string hello = exchange is CoopExchange ? "coop-v2" : "hello";
        await writer.WriteLineAsync(hello.AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);

        var reply = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        if (reply is null)
        {
            throw new IOException("The host disconnected before replying.");
        }

        string welcome = exchange is CoopExchange ? "welcome-coop-v2" : "welcome";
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
}
