using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using terraria.Players;

namespace terraria.Networking;

internal sealed class CoopPositions
{
    internal sealed record PlayerSnapshot(
        Vector2 Position, string AnimationName, bool FacingRight, TimeSpan SampleTime);

    private readonly object _positionLock = new();
    private PlayerSnapshot _latestLocalPosition;
    private PlayerSnapshot _latestRemotePosition;

    public void Publish(PlayerSnapshot snapshot)
    {
        lock (_positionLock)
        {
            _latestLocalPosition = snapshot;
        }
    }

    public PlayerSnapshot TakeRemotePosition()
    {
        lock (_positionLock)
        {
            var snapshot = _latestRemotePosition;
            _latestRemotePosition = null;
            return snapshot;
        }
    }

    public void Receive(string message)
    {
        if (message == "position")
        {
            return;
        }

        var parts = message.Split(' ');
        if (parts.Length != 6 || parts[0] != "position" ||
            !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
            !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) ||
            !float.IsFinite(x) || !float.IsFinite(y) ||
            !Enum.IsDefined(typeof(Player.PlayerState), parts[3]) ||
            parts[4] is not ("0" or "1") ||
            !long.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out long sampleTicks))
        {
            throw new IOException("Invalid co-op player snapshot.");
        }

        lock (_positionLock)
        {
            _latestRemotePosition = new PlayerSnapshot(
                new Vector2(x, y), parts[3], parts[4] == "1", TimeSpan.FromTicks(sampleTicks));
        }
    }

    public async Task WriteLocalAsync(StreamWriter writer, CancellationToken cancellationToken)
    {
        PlayerSnapshot snapshot;
        lock (_positionLock)
        {
            snapshot = _latestLocalPosition;
        }

        // A bare position message means the game has yet to publish its first coordinates.
        string message = snapshot is null
            ? "position"
            : FormattableString.Invariant($"position {snapshot.Position.X:R} {snapshot.Position.Y:R} {snapshot.AnimationName} {(snapshot.FacingRight ? 1 : 0)} {snapshot.SampleTime.Ticks}");
        await writer.WriteLineAsync(message.AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
