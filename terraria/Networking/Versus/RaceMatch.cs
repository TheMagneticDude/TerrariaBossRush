using System;
using terraria.Networking;

namespace terraria;

internal sealed class RaceMatch(MultiplayerRole role, RaceSnapshot local, long clockOffset)
{
    public RaceSnapshot Local { get; private set; } = local;

    public TimeSpan Elapsed => Local.State switch
    {
        RaceState.Ready => TimeSpan.Zero,
        RaceState.Finished or RaceState.Died => TimeSpan.FromTicks(Local.ElapsedTicks),
        _ => TimeSpan.FromTicks(RaceSnapshotExchange.ClockTicks + clockOffset - Local.StartClockTicks)
    };

    public void Advance(RaceSnapshot opponent)
    {
        if (Local.State == RaceState.Ready)
        {
            if (role == MultiplayerRole.Guest && opponent.StartClockTicks == 0)
                return;

            long start = role == MultiplayerRole.Host
                ? RaceSnapshotExchange.ClockTicks + clockOffset + TimeSpan.FromSeconds(3).Ticks
                : opponent.StartClockTicks;
            Local = Local with { State = RaceState.Countdown, StartClockTicks = start };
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
