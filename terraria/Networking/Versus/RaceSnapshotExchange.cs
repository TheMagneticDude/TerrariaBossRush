using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace terraria.Networking;

internal sealed class RaceSnapshotExchange(string username) : ISnapshotExchange
{
    private RaceSnapshot _local = new(username);
    private RaceSnapshot _remote;
    private long _clockOffset;

    public static long ClockTicks => Stopwatch.GetElapsedTime(0, Stopwatch.GetTimestamp()).Ticks;
    public long ClockOffset => Interlocked.Read(ref _clockOffset);
    public void SetClockOffset(long offset) => Interlocked.Exchange(ref _clockOffset, offset);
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
