using System;
using System.IO;
using System.Text.Json;

namespace terraria.Networking;

internal sealed record OnlineRelayOptions(Uri Endpoint, string PlaytestKey)
{
    private const string DefaultUrl = "wss://nas.tail8c52c4.ts.net:8443/ws";
    private sealed record Settings(string Url, string PlaytestKey);

    public static OnlineRelayOptions Read()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "bossrush-online.json");
        Settings settings = null;
        try
        {
            if (File.Exists(file))
            {
                settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(file),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new OnlineRelayException("Could not read bossrush-online.json.");
        }

        string url = Environment.GetEnvironmentVariable("BOSSRUSH_RELAY_URL") ?? settings?.Url ?? DefaultUrl;
        string key = Environment.GetEnvironmentVariable("BOSSRUSH_PLAYTEST_KEY") ?? settings?.PlaytestKey;
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri endpoint) ||
            (endpoint.Scheme != "wss" && !(endpoint.Scheme == "ws" && endpoint.IsLoopback)) ||
            endpoint.UserInfo.Length != 0 || endpoint.Fragment.Length != 0)
        {
            throw new OnlineRelayException("Use a secure wss:// relay URL, or ws:// for local testing.");
        }

        return new OnlineRelayOptions(endpoint, key);
    }
}
