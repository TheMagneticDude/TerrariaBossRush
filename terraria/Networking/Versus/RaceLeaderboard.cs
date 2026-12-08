using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace terraria.Networking;

internal static class RaceLeaderboard
{
    private static readonly string ScorePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TerrariaBossRush", "vs-leaderboard.json");

    private static Dictionary<string, long> Read()
    {
        if (!File.Exists(ScorePath))
            return new(StringComparer.OrdinalIgnoreCase);

        var scores = JsonSerializer.Deserialize<Dictionary<string, long>>(File.ReadAllText(ScorePath));
        var records = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (scores != null)
        {
            foreach (var (name, ticks) in scores)
                records[name] = records.TryGetValue(name, out long best) ? Math.Min(best, ticks) : ticks;
        }
        return records;
    }

    public static string Display()
    {
        try
        {
            var scores = Read();
            return scores.Count == 0 ? "No completed races yet." : string.Join("\n",
                scores.OrderBy(score => score.Value).ThenBy(score => score.Key).Take(10)
                    .Select((score, index) => $"{index + 1}. {score.Key}  {FormatTime(score.Value)}"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return "Could not read leaderboard.";
        }
    }

    public static void Record(RaceSnapshot result)
    {
        var scores = Read();
        if (scores.TryGetValue(result.Username, out long best) && best <= result.ElapsedTicks)
            return;

        scores[result.Username] = result.ElapsedTicks;
        Directory.CreateDirectory(Path.GetDirectoryName(ScorePath));
        string pending = ScorePath + ".tmp";
        File.WriteAllText(pending, JsonSerializer.Serialize(scores));
        File.Move(pending, ScorePath, overwrite: true);
    }

    public static string FormatTime(long ticks)
    {
        var time = TimeSpan.FromTicks(ticks);
        return $"{(long)time.TotalMinutes:00}:{time.Seconds:00}.{time.Milliseconds:000}";
    }
}
