using System.Net;
using System.Net.Sockets;
using System.Text;
var ipEndPoint = new IPEndPoint(IPAddress.Loopback, 5050);

using TcpClient client = new();
await client.ConnectAsync(ipEndPoint);
await using NetworkStream stream = client.GetStream();

using var reader = new StreamReader(stream, leaveOpen:true);
using var writer = new StreamWriter(stream, leaveOpen:true);
await writer.WriteLineAsync("Hello");
await writer.FlushAsync();

string? reply = await reader.ReadLineAsync();
Console.WriteLine(reply is null ? "The server disconnected before replying." : $"Server replied: {reply}");