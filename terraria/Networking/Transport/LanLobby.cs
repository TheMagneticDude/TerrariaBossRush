using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal static class LanLobby
{ 
    internal const int CoopDiscoveryPort = 5052;
    internal const int RaceDiscoveryPort = 5053;
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 6;

    public static string CreateCode() => RandomNumberGenerator.GetString(Alphabet, CodeLength);

    public static bool IsCode(string code)
    {
        if (code.Length != CodeLength)
            return false;

        foreach (char character in code)
        {
            if (!Alphabet.Contains(character))
                return false;
        }

        return true;
    }

    public static async Task AdvertiseAsync(UdpClient socket, string code, CancellationToken cancellationToken)
    {
        byte[] query = Query(code);
        byte[] reply = Reply(code);
        while (!cancellationToken.IsCancellationRequested)
        {
            var packet = await socket.ReceiveAsync(cancellationToken).ConfigureAwait(false);
            if (packet.Buffer.AsSpan().SequenceEqual(query))
                await socket.SendAsync(reply, packet.RemoteEndPoint, cancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task<string> FindHostAsync(string code, int discoveryPort, CancellationToken cancellationToken)
    {
        using var socket = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
        byte[] query = Query(code);
        byte[] reply = Reply(code);
        var targets = DiscoveryTargets();

        for (int attempt = 0; attempt < 6; attempt++)
        {
            foreach (var target in targets)
            {
                try
                {
                    await socket.SendAsync(query, new IPEndPoint(target, discoveryPort), cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (SocketException exception) when (target != IPAddress.Loopback)
                {
                    Console.WriteLine($"LAN discovery to {target}: {exception.Message}");
                }
            }

            using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            wait.CancelAfter(TimeSpan.FromMilliseconds(500));
            try
            {
                while (true)
                {
                    var packet = await socket.ReceiveAsync(wait.Token).ConfigureAwait(false);
                    if (packet.RemoteEndPoint.Port == discoveryPort && packet.Buffer.AsSpan().SequenceEqual(reply))
                        return packet.RemoteEndPoint.Address.ToString();
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Retry in case the broadcast or reply was missed.
            }
        }

        throw new TimeoutException($"No LAN lobby found for code {code}.");
    }

    internal static HashSet<IPAddress> DiscoveryTargets()
    {
        var targets = new HashSet<IPAddress> { IPAddress.Loopback, IPAddress.Broadcast };
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up ||
                network.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;

            foreach (var address in network.GetIPProperties().UnicastAddresses)
            {
                if (address.Address.AddressFamily != AddressFamily.InterNetwork || address.PrefixLength >= 31)
                    continue;

                byte[] broadcast = address.Address.GetAddressBytes();
                int prefix = address.PrefixLength;
                for (int index = 0; index < broadcast.Length; index++)
                {
                    int hostBits = Math.Clamp((index + 1) * 8 - prefix, 0, 8);
                    broadcast[index] |= (byte)((1 << hostBits) - 1);
                }
                targets.Add(new IPAddress(broadcast));
            }
        }

        return targets;
    }

    private static byte[] Query(string code) => Encoding.ASCII.GetBytes($"TerrariaBossRush:find:{code}");
    private static byte[] Reply(string code) => Encoding.ASCII.GetBytes($"TerrariaBossRush:host:{code}");
}
