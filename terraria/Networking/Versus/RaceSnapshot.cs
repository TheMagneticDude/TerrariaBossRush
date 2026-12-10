namespace terraria.Networking;

internal enum RaceState
{
    Ready,
    Countdown,
    Running,
    Finished,
    Died
}

internal enum RaceResult
{
    Pending,
    LocalWin,
    RemoteWin,
    Tie,
    NoFinishers
}

internal sealed record RaceSnapshot(
    string Username, long ElapsedTicks = 0,
    RaceState State = RaceState.Ready, int Stage = 1, long StartClockTicks = 0)
{
    public bool IsTerminal => State is RaceState.Finished or RaceState.Died;

    public RaceResult ResultAgainst(RaceSnapshot opponent, bool opponentDisconnected = false)
    {
        if (!IsTerminal || (!opponent.IsTerminal && !opponentDisconnected))
            return RaceResult.Pending;
        bool opponentDidNotFinish = opponent.State != RaceState.Finished;
        if (State == RaceState.Died)
            return opponentDidNotFinish ? RaceResult.NoFinishers : RaceResult.RemoteWin;
        if (opponentDidNotFinish)
            return RaceResult.LocalWin;

        long localMilliseconds = ElapsedTicks / System.TimeSpan.TicksPerMillisecond;
        long remoteMilliseconds = opponent.ElapsedTicks / System.TimeSpan.TicksPerMillisecond;
        return localMilliseconds.CompareTo(remoteMilliseconds) switch
        {
            < 0 => RaceResult.LocalWin,
            > 0 => RaceResult.RemoteWin,
            _ => RaceResult.Tie
        };
    }
}
