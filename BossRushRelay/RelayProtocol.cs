using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BossRush.Online;

internal static class RelayProtocol
{
    public const string Version = "bossrush-v2";
    public const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int CodeLength = 6;
    public const int MaxMessageBytes = 64 * 1024;
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(18);
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

    public static bool IsCode(string code)
    {
        if (code.Length != CodeLength)
            return false;

        foreach (char character in code)
        {
            if (!CodeAlphabet.Contains(character))
                return false;
        }

        return true;
    }

    public static async ValueTask<string> ReadAsync(WebSocket socket, Memory<byte> buffer, CancellationToken token)
    {
        int length = 0;
        while (length < buffer.Length)
        {
            var fragment = await socket.ReceiveAsync(buffer[length..], token).ConfigureAwait(false);
            if (fragment.MessageType == WebSocketMessageType.Close)
                return null;
            if (fragment.MessageType != WebSocketMessageType.Text)
                throw new InvalidDataException("Only text messages are supported.");

            length += fragment.Count;
            if (length > MaxMessageBytes)
                break;
            if (fragment.EndOfMessage)
                return Utf8.GetString(buffer.Span[..length]);
        }

        throw new InvalidDataException("Message exceeds the size limit.");
    }

    public static ValueTask WriteAsync(WebSocket socket, string message, CancellationToken token) =>
        socket.SendAsync(Utf8.GetBytes(message).AsMemory(), WebSocketMessageType.Text, true, token);
}
