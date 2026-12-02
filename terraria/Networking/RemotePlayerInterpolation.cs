using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using terraria.Players;

namespace terraria.Networking;

internal sealed class RemotePlayerInterpolation
{
    private static readonly TimeSpan DisplayDelay = TimeSpan.FromMilliseconds(75);

    private readonly Queue<CoopPositions.PlayerSnapshot> _upcoming = new();
    private CoopPositions.PlayerSnapshot _previous;
    private double _senderTimeOffsetSeconds;
    private TimeSpan _latestSampleTime;

    public void AddSnapshot(CoopPositions.PlayerSnapshot pose, TimeSpan time)
    {
        if (_previous is null)
        {
            _previous = pose;
            _senderTimeOffsetSeconds = (pose.SampleTime - time).TotalSeconds;
        }
        else if (pose.SampleTime > _latestSampleTime)
        {
            _upcoming.Enqueue(pose);
        }
        else
        {
            return;
        }

        _latestSampleTime = pose.SampleTime;
    }

    public void ApplyPose(Player player, TimeSpan now)
    {
        if (_previous is null)
        {
            return;
        }

        double displayTime = (now - DisplayDelay).TotalSeconds + _senderTimeOffsetSeconds;
        while (_upcoming.TryPeek(out var next) && next.SampleTime.TotalSeconds <= displayTime)
        {
            _previous = _upcoming.Dequeue();
        }

        Vector2 position = _previous.Position;
        if (displayTime > _previous.SampleTime.TotalSeconds && _upcoming.TryPeek(out var following))
        {
            double elapsed = displayTime - _previous.SampleTime.TotalSeconds;
            double interval = (following.SampleTime - _previous.SampleTime).TotalSeconds;
            position = Vector2.Lerp(position, following.Position, (float)(elapsed / interval));
        }

        player.ApplyRemotePose(position, _previous.AnimationName, _previous.FacingRight);
    }
}
