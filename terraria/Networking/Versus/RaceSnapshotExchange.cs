using System.IO;
using System.Text.Json;
using System.Threading;

namespace terraria.Networking;

internal sealed class RaceSnapshotExchange(string username) : ISnapshotExchange
{
    private RaceSnapshot _local = new(username);
    private RaceSnapshot _remote;

    public RaceSnapshot Local => Volatile.Read(ref _local);
    public RaceSnapshot Remote => Volatile.Read(ref _remote);

    public void Publish(RaceSnapshot snapshot) => Volatile.Write(ref _local, snapshot);

    public string FormatLocal() => JsonSerializer.Serialize(Local);

    public void Receive(string message)
    {
        var snapshot = JsonSerializer.Deserialize<RaceSnapshot>(message);
        if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.Username))
            throw new IOException("Invalid VS race snapshot.");
        Volatile.Write(ref _remote, snapshot);
    }
}
