using System;
using System.Diagnostics;
using terraria.Networking;

namespace terraria;

internal sealed class RaceMatch(MultiplayerRole role, RaceSnapshot local)
{
    private long _startTimestamp;

    public RaceSnapshot Local { get; private set; } = local;

    public TimeSpan Elapsed => Local.State switch
    {
        RaceState.Ready => TimeSpan.Zero,
        RaceState.Finished or RaceState.Died => TimeSpan.FromTicks(Local.ElapsedTicks),
        _ => Stopwatch.GetElapsedTime(_startTimestamp)
    };

    public void Advance(RaceSnapshot opponent)
    {
        if (Local.State == RaceState.Ready)
        {
            if (role == MultiplayerRole.Guest && opponent.State == RaceState.Ready)
                return;

            // Stopwatch timestamps are local to each machine.
            _startTimestamp = Stopwatch.GetTimestamp();
            if (role == MultiplayerRole.Host || opponent.State == RaceState.Countdown)
                _startTimestamp += 3 * Stopwatch.Frequency;
            Local = Local with { State = RaceState.Countdown };
        }

        if (Local.State == RaceState.Countdown && Elapsed >= TimeSpan.Zero)
            Local = Local with { State = RaceState.Running };
    }

    public void UpdateProgress(int stage, bool playerDied, bool rushComplete)
    {
        if (Local.State != RaceState.Running)
            return;

        RaceState state = playerDied ? RaceState.Died :
            rushComplete ? RaceState.Finished : RaceState.Running;
        if (state != Local.State || stage != Local.Stage)
        {
            Local = Local with
            {
                State = state,
                Stage = stage,
                ElapsedTicks = state == RaceState.Running ? 0 : Elapsed.Ticks
            };
        }
    }
}
