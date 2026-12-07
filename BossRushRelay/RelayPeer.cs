using System.Net.WebSockets;
using System.Threading.Channels;
using BossRush.Online;

namespace BossRushRelay;

internal sealed class RelayPeer
{
    private readonly object _gate = new();
    private readonly Queue<string> _controls = new();
    private readonly Channel<bool> _changed = Channel.CreateBounded<bool>(1);
    private string _snapshot;
    private bool _complete;

    public void Control(string message)
    {
        lock (_gate)
        {
            if (_complete)
                return;
            if (_controls.Count == 8)
                _complete = true;
            else
                _controls.Enqueue(message);
        }
        _changed.Writer.TryWrite(true);
    }

    public void Snapshot(string message)
    {
        lock (_gate)
        {
            if (_complete)
                return;
            _snapshot = message;
        }
        _changed.Writer.TryWrite(true);
    }

    public void Complete()
    {
        lock (_gate)
        {
            _complete = true;
            _snapshot = null;
        }
        _changed.Writer.TryWrite(true);
    }

    public async Task SendAsync(WebSocket socket, CancellationToken token)
    {
        while (await _changed.Reader.WaitToReadAsync(token))
        {
            _changed.Reader.TryRead(out _);
            while (true)
            {
                string message;
                lock (_gate)
                {
                    if (!_controls.TryDequeue(out message))
                    {
                        if (_complete)
                            return;
                        message = _snapshot;
                        _snapshot = null;
                    }
                }

                if (message == null)
                    break;

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                await RelayProtocol.WriteAsync(socket, message, timeout.Token);
            }
        }
    }
}
