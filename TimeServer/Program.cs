using System.Net;
using System.Net.Sockets;
using System.Text;
var ipEndPoint = new IPEndPoint(IPAddress.Loopback, 5050);
TcpListener listener = new(ipEndPoint);

try
{    
    listener.Start();

    using TcpClient handler = await listener.AcceptTcpClientAsync();
    await using NetworkStream stream = handler.GetStream();
    using var reader = new StreamReader(stream, leaveOpen: true);
    using var writer = new StreamWriter(stream, leaveOpen: true);

    string? message = await reader.ReadLineAsync();
    if (message is null)
    {
        Console.WriteLine("The client disconnected");
        return;
    }
    Console.WriteLine($"Client sent: {message}");
    await writer.WriteLineAsync("welcome");
    await writer.FlushAsync();
}
finally
{
    listener.Stop();
}