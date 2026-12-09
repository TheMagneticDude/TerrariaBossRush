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
    private RaceSnapshot _formattedSnapshot;
    private string _formattedMessage;
    private string _lastReceivedMessage;

    public static long ClockTicks => Stopwatch.GetElapsedTime(0, Stopwatch.GetTimestamp()).Ticks;
    public long ClockOffset => Interlocked.Read(ref _clockOffset);
    public void SetClockOffset(long offset) => Interlocked.Exchange(ref _clockOffset, offset);
    public RaceSnapshot Local => Volatile.Read(ref _local);
    public RaceSnapshot Remote => Volatile.Read(ref _remote);

    public void Publish(RaceSnapshot snapshot) => Volatile.Write(ref _local, snapshot);

    public string FormatLocal()
    {
        var snapshot = Local;
        if (snapshot != _formattedSnapshot)
        {
            _formattedMessage = JsonSerializer.Serialize(snapshot);
            _formattedSnapshot = snapshot;
        }
        return _formattedMessage;
    }

    public void Receive(string message)
    {
        if (message == _lastReceivedMessage)
            return;

        var snapshot = JsonSerializer.Deserialize<RaceSnapshot>(message);
        if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.Username))
            throw new IOException("Invalid VS race snapshot.");
        _lastReceivedMessage = message;
        Volatile.Write(ref _remote, snapshot);
    }
}
