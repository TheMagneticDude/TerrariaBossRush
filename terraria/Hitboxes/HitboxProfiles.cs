using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;

namespace terraria.Hitboxes;

internal sealed record HitboxProfile(string Sprite, int Frame, HitboxRectangle[] Rectangles);

internal readonly record struct HitboxRectangle(int X, int Y, int Width, int Height)
{
    public Rectangle Bounds => new(X, Y, Width, Height);
}

internal static class HitboxProfiles
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true
    };

    private static Dictionary<string, HitboxProfile> _profiles;

    public static string FilePath { get; } = FindFilePath();
    public static string LoadError { get; private set; }

    public static string FrameId(string spriteId, int frame) => $"{spriteId}/Frame{frame + 1}";

    public static HitboxProfile Find(string id)
    {
        EnsureLoaded();
        return id == null ? null : _profiles.GetValueOrDefault(id);
    }

    public static void Save(string id, HitboxProfile profile)
    {
        EnsureLoaded();
        if (LoadError != null)
        {
            throw new IOException(LoadError);
        }

        var updated = new Dictionary<string, HitboxProfile>(_profiles, StringComparer.Ordinal)
        {
            [id] = profile
        };

        string directory = Path.GetDirectoryName(FilePath);
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, $".hitboxes-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(updated, JsonOptions));
            File.Move(temporaryPath, FilePath, overwrite: true);
            _profiles = updated;
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private static void EnsureLoaded()
    {
        if (_profiles != null)
        {
            return;
        }

        _profiles = new Dictionary<string, HitboxProfile>(StringComparer.Ordinal);
        try
        {
            string bundledPath = Path.Combine(AppContext.BaseDirectory, "HitboxProfiles.json");
            string loadPath = File.Exists(FilePath) ? FilePath : bundledPath;
            if (!File.Exists(loadPath))
            {
                return;
            }

            var loaded = JsonSerializer.Deserialize<Dictionary<string, HitboxProfile>>(
                File.ReadAllText(loadPath), JsonOptions);
            if (loaded == null)
            {
                throw new JsonException("Expected a collection of hitbox profiles.");
            }

            foreach (var (id, profile) in loaded)
            {
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(profile?.Sprite) ||
                    profile.Frame < 0 || profile.Rectangles == null || profile.Rectangles.Length == 0 ||
                    Array.Exists(profile.Rectangles, rectangle => rectangle.Width <= 0 || rectangle.Height <= 0))
                {
                    throw new JsonException($"Invalid hitbox profile '{id}'.");
                }
            }

            _profiles = loaded;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            LoadError = $"Unable to read hitbox profiles. {exception.Message}";
        }
    }

    private static string FindFilePath()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "terraria.csproj")))
            {
                return Path.Combine(directory.FullName, "HitboxProfiles.json");
            }
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CSE3902", "HitboxProfiles.json");
    }
}
