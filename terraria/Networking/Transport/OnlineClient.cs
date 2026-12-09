using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using BossRush.Online;

namespace terraria.Networking;

internal sealed class OnlineRelayException(string message) : IOException(message);

internal static class OnlineClient
{
    public static async Task RunAsync(string code, ISnapshotExchange exchange, Action<string> onCode,
        TaskCompletionSource ready, CancellationToken token)
    {
        var options = OnlineRelayOptions.Read();
        using var socket = new ClientWebSocket();
        socket.Options.AddSubProtocol(RelayProtocol.Version);
        socket.Options.CollectHttpResponseDetails = true;
        if (!string.IsNullOrEmpty(options.PlaytestKey))
            socket.Options.SetRequestHeader("X-BossRush-Key", options.PlaytestKey);

        using (var connecting = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            connecting.CancelAfter(TimeSpan.FromSeconds(8));
            try
            {
                await socket.ConnectAsync(options.Endpoint, connecting.Token).ConfigureAwait(false);
                string mode = "";
                if (exchange is RaceSnapshotExchange race)
                {
                    await SynchronizeRaceClockAsync(socket, race, connecting.Token).ConfigureAwait(false);
                    mode = " VS";
                }

                await RelayProtocol.WriteAsync(socket, code == null ? $"HOST{mode}" : $"JOIN{mode} {code}", connecting.Token)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (!token.IsCancellationRequested && ex is WebSocketException or OperationCanceledException)
            {
                throw new OnlineRelayException(socket.HttpStatusCode switch
                {
                    HttpStatusCode.UpgradeRequired => "Online play requires a game build compatible with the online relay.",
                    HttpStatusCode.Unauthorized => "Online play requires a valid playtest key for this relay.",
                    HttpStatusCode.TooManyRequests => "The online relay is busy. Try again shortly.",
                    _ => "Could not reach the online relay."
                });
            }
        }

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        Task receive = ReceiveAsync(socket, exchange, onCode, ready, lifetime.Token);
        Task send = SendAsync(socket, exchange, ready.Task, lifetime.Token);
        try
        {
            await (await Task.WhenAny(receive, send).ConfigureAwait(false)).ConfigureAwait(false);
        }
        finally
        {
            lifetime.Cancel();
            try
            {
                await Task.WhenAll(receive, send).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or WebSocketException)
            {
                // The first completed pump determines the connection outcome.
            }

            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using var close = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                try
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty, close.Token)
                        .ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is OperationCanceledException or WebSocketException)
                {
                }
            }
        }
    }

    private static async Task SynchronizeRaceClockAsync(ClientWebSocket socket, RaceSnapshotExchange race,
        CancellationToken token)
    {
        long sent = RaceSnapshotExchange.ClockTicks;
        await RelayProtocol.WriteAsync(socket, "CLOCK", token).ConfigureAwait(false);
        var buffer = new byte[RelayProtocol.MaxMessageBytes + 1];
        string reply = await RelayProtocol.ReadAsync(socket, buffer, token).ConfigureAwait(false);
        long received = RaceSnapshotExchange.ClockTicks;
        if (reply == "ERROR MALFORMED")
            throw new OnlineRelayException("This relay needs an update to support Online VS.");
        if (reply == null || !reply.StartsWith("CLOCK ", StringComparison.Ordinal) ||
            !long.TryParse(reply.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out long relayClock))
            throw new OnlineRelayException("Could not synchronize the Online VS race clock.");

        race.SetClockOffset(relayClock - (sent + (received - sent) / 2));
    }

    private static async Task ReceiveAsync(ClientWebSocket socket, ISnapshotExchange exchange, Action<string> onCode,
        TaskCompletionSource ready, CancellationToken token)
    {
        var buffer = new byte[RelayProtocol.MaxMessageBytes + 1];
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        while (!token.IsCancellationRequested)
        {
            deadline.CancelAfter(RelayProtocol.IdleTimeout);
            string message;
            try
            {
                message = await RelayProtocol.ReadAsync(socket, buffer, deadline.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                throw new OnlineRelayException("The online relay stopped responding.");
            }

            if (message == null)
                return;
            if (message == "READY")
                ready.TrySetResult();
            else if (message == "PONG")
                continue;
            else if (message.StartsWith("ERROR ", StringComparison.Ordinal))
                throw new OnlineRelayException(ErrorMessage(message[6..]));
            else if (message.StartsWith("CODE ", StringComparison.Ordinal) && RelayProtocol.IsCode(message[5..]))
                onCode(message[5..]);
            else if (ready.Task.IsCompletedSuccessfully)
            {
                if (exchange is RaceSnapshotExchange)
                {
                    if (!message.StartsWith("race ", StringComparison.Ordinal))
                        throw new OnlineRelayException("The relay sent an unexpected race message.");
                    message = message[5..];
                }
                exchange.Receive(message);
            }
            else
                throw new OnlineRelayException("The relay sent an unexpected response.");
        }
    }

    private static async Task SendAsync(ClientWebSocket socket, ISnapshotExchange exchange, Task ready, CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(33));
        long lastPing = System.Diagnostics.Stopwatch.GetTimestamp();
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            if (System.Diagnostics.Stopwatch.GetElapsedTime(lastPing) >= TimeSpan.FromSeconds(5))
            {
                await RelayProtocol.WriteAsync(socket, "PING", timeout.Token).ConfigureAwait(false);
                lastPing = System.Diagnostics.Stopwatch.GetTimestamp();
            }
            else if (ready.IsCompletedSuccessfully)
            {
                string snapshot = exchange.FormatLocal();
                if (exchange is RaceSnapshotExchange)
                    snapshot = "race " + snapshot;
                await RelayProtocol.WriteAsync(socket, snapshot, timeout.Token).ConfigureAwait(false);
            }
        }
    }

    private static string ErrorMessage(string code) => code switch
    {
        "INVALID_CODE" => "Enter a valid six-character lobby code.",
        "NOT_FOUND" => "No online lobby was found for that code.",
        "WRONG_MODE" => "That lobby is for a different game mode. Check whether the host selected Co-op or VS.",
        "FULL" => "That online lobby already has two players.",
        "CAPACITY" => "The relay has reached its lobby limit. Try again shortly.",
        "RATE" => "The relay is receiving too many requests. Try again shortly.",
        "EXPIRED" => "The online lobby expired while waiting for a guest.",
        "TIMEOUT" => "The online connection timed out.",
        "PEER_LEFT" => "The other player disconnected.",
        _ => "The relay rejected an unexpected message."
    };
}
