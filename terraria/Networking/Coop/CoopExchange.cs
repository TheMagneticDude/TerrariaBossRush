using System;
using System.IO;
using System.Text.Json;
using BossRush.Online;

namespace terraria.Networking;

internal sealed class CoopExchange(MultiplayerRole role) : ISnapshotExchange
{
    private readonly object _gate = new();
    private CoopInput _localInput;
    private CoopFrame _localFrame;
    private CoopInput _input;
    private CoopFrame _frame;

    public void Publish(CoopInput input)
    {
        lock (_gate)
            _localInput = input;
    }

    public void Publish(CoopFrame frame)
    {
        lock (_gate)
            _localFrame = frame;
    }

    public string FormatLocal()
    {
        CoopInput input;
        CoopFrame frame;
        lock (_gate)
        {
            input = _localInput;
            frame = _localFrame;
        }

        if (input != null)
            return "input " + JsonSerializer.Serialize(input);
        return frame == null ? "coop" : "world " + JsonSerializer.Serialize(frame);
    }

    public void Receive(string message)
    {
        if (message == "coop")
            return;

        try
        {
            if (message.Length <= RelayProtocol.MaxMessageBytes)
            {
                if (role == MultiplayerRole.Host && message.StartsWith("input ", StringComparison.Ordinal))
                {
                    var input = JsonSerializer.Deserialize<CoopInput>(message.AsSpan(6));
                    if (input?.Presses?.Length == CoopInput.Actions.Length &&
                        Math.Abs(input.AimX) <= 1_000_000 && Math.Abs(input.AimY) <= 1_000_000)
                    {
                        lock (_gate)
                            _input = input;
                        return;
                    }
                }
                else if (role == MultiplayerRole.Guest && message.StartsWith("world ", StringComparison.Ordinal))
                {
                    var frame = JsonSerializer.Deserialize<CoopFrame>(message.AsSpan(6));
                    if (frame?.Host != null && frame.Guest != null &&
                        frame.Bosses?.Length <= 100 && frame.Shots?.Length <= 256)
                    {
                        lock (_gate)
                            _frame = frame;
                        return;
                    }
                }
            }
        }
        catch (JsonException exception)
        {
            throw new IOException("Invalid co-op snapshot.", exception);
        }

        throw new IOException("Invalid co-op snapshot.");
    }

    public CoopInput TakeInput()
    {
        lock (_gate)
        {
            var input = _input;
            _input = null;
            return input;
        }
    }

    public CoopFrame TakeFrame()
    {
        lock (_gate)
        {
            var frame = _frame;
            _frame = null;
            return frame;
        }
    }
}
