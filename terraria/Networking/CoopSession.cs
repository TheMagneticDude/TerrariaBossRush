using System;
using System.Threading;
using System.Threading.Tasks;

namespace terraria.Networking;

internal enum CoopRole
{
    Host,
    Guest
}

internal sealed class CoopSession : IDisposable
{
    private readonly CoopHost _host = new();
    private readonly CoopClient _client = new();
    private ConnectionAttempt _attempt;

    private sealed record ConnectionAttempt(
        CoopRole Role, CancellationTokenSource Cancellation, Task Connection, Task Handshake, CoopPositions Positions);

    public CoopRole? Role { get; private set; }

    public void Host() => Start(_host.RunAsync, CoopRole.Host, "Waiting for a guest on 127.0.0.1:5050...");
    public void Join() => Start(_client.RunAsync, CoopRole.Guest, "Connecting to 127.0.0.1:5050...");

    private void Start(
        Func<Action, CoopPositions, CancellationToken, Task> runAsync, CoopRole role, string waitingMessage)
    {
        if (_attempt != null)
        {
            return;
        }

        var cancellation = new CancellationTokenSource();
        var handshake = new TaskCompletionSource();
        var positions = new CoopPositions();
        Task connection = runAsync(() => handshake.TrySetResult(), positions, cancellation.Token);
        _attempt = new ConnectionAttempt(role, cancellation, connection, handshake.Task, positions);
        if (!connection.IsCompleted)
        {
            Console.WriteLine(waitingMessage);
        }
    }

    public void Update()
    {
        if (_attempt is not { } attempt)
        {
            return;
        }

        if (attempt.Connection.IsCompleted)
        {
            if (attempt.Connection.IsFaulted)
            {
                Console.WriteLine($"Co-op {attempt.Role}: {attempt.Connection.Exception.GetBaseException().Message}");
            }

            Role = null;
            attempt.Cancellation.Dispose();
            _attempt = null;
            return;
        }

        if (Role == null && !attempt.Cancellation.IsCancellationRequested && attempt.Handshake.IsCompletedSuccessfully)
        {
            Role = attempt.Role;
            Console.WriteLine($"Co-op connected as {Role}.");
        }
    }

    public void PublishPlayerSnapshot(CoopPositions.PlayerSnapshot snapshot) => _attempt?.Positions.Publish(snapshot);

    public CoopPositions.PlayerSnapshot TakeRemoteSnapshot() => _attempt?.Positions.TakeRemotePosition();

    public void Stop()
    {
        Role = null;
        _attempt?.Cancellation.Cancel();
    }

    public void Dispose()
    {
        Stop();
        if (_attempt is { } attempt)
        {
            _attempt = null;
            _ = DisposeConnectionAsync(attempt.Connection, attempt.Cancellation);
        }
    }

    private static async Task DisposeConnectionAsync(Task connection, CancellationTokenSource cancellation)
    {
        try
        {
            await connection.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            if (exception is not OperationCanceledException)
            {
                Console.WriteLine($"Co-op shutdown: {exception.Message}");
            }
        }
        finally
        {
            cancellation.Dispose();
        }
    }
}
