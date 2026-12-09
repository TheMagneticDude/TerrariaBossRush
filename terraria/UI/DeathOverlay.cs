using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace terraria.UI;

public static class DeathOverlay
{
    // A small pixel font keeps the overlay independent of installed system fonts.
    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['Y'] = ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
        ['O'] = ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['U'] = ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
        ['D'] = ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
        ['I'] = ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
        ['E'] = ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
        ['P'] = ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
        ['R'] = ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
        ['S'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
        ['T'] = ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
        ['A'] = ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
        ['W'] = ["10001", "10001", "10001", "10101", "10101", "10101", "01010"],
        ['N'] = ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
        ['!'] = ["00100", "00100", "00100", "00100", "00100", "00000", "00100"],
        ['F'] = ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
        ['M'] = ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
        ['B'] = ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
        ['H'] = ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
        ['C'] = ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
        ['L'] = ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
        ['1'] = ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
        ['2'] = ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
        ['3'] = ["11110", "00001", "00001", "01110", "00001", "00001", "11110"]
    };

    private readonly record struct PixelText(Rectangle[] Geometry, int Length)
    {
        public PixelText(string text) : this(BuildTextGeometry(text), text.Length) { }
    }

    private static readonly PixelText Title = new("YOU DIED");
    private static readonly PixelText Prompt = new("PRESS R TO RESTART");
    private static readonly PixelText VictoryTitle = new("YOU WIN!");
    private static readonly PixelText VictoryPrompt = new("PRESS ENTER FOR MENU");
    private static readonly PixelText RaceLossTitle = new("YOU LOST");
    private static readonly PixelText BothDnfTitle = new("BOTH DNF");
    private static readonly PixelText RaceMenuPrompt = new("PRESS ESC FOR MENU");
    private static readonly PixelText[] CountdownNumbers = [new("1"), new("2"), new("3")];

    public static void Draw(SpriteBatch spriteBatch, Texture2D pixel) =>
        DrawOverlay(spriteBatch, pixel, Title, Prompt, new Color(255, 80, 80));

    internal static void DrawVictory(SpriteBatch spriteBatch, Texture2D pixel) =>
        DrawOverlay(spriteBatch, pixel, VictoryTitle, VictoryPrompt, Color.Gold);

    internal static void DrawRaceVictory(SpriteBatch spriteBatch, Texture2D pixel) =>
        DrawOverlay(spriteBatch, pixel, VictoryTitle, RaceMenuPrompt, Color.Gold);

    internal static void DrawRaceLoss(SpriteBatch spriteBatch, Texture2D pixel) =>
        DrawOverlay(spriteBatch, pixel, RaceLossTitle, RaceMenuPrompt, new Color(255, 80, 80));

    internal static void DrawBothDnf(SpriteBatch spriteBatch, Texture2D pixel) =>
        DrawOverlay(spriteBatch, pixel, BothDnfTitle, RaceMenuPrompt, new Color(255, 80, 80));

    internal static void DrawCountdown(SpriteBatch spriteBatch, Texture2D pixel, int seconds)
    {
        Viewport viewport = spriteBatch.GraphicsDevice.Viewport;
        spriteBatch.Draw(pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.45f);

        int scale = System.Math.Clamp(viewport.Height / 55, 1, 14);
        DrawCenteredText(spriteBatch, pixel, CountdownNumbers[seconds - 1], viewport.Width,
            (viewport.Height - 7 * scale) / 2, scale, Color.Gold);
    }

    private static void DrawOverlay(SpriteBatch spriteBatch, Texture2D pixel,
        PixelText title, PixelText prompt, Color titleColor)
    {
        System.ArgumentNullException.ThrowIfNull(spriteBatch);
        System.ArgumentNullException.ThrowIfNull(pixel);
        Viewport viewport = spriteBatch.GraphicsDevice.Viewport;
        spriteBatch.Draw(pixel, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.7f);

        int titleScale = System.Math.Max(1, System.Math.Min(8, viewport.Width / 60));
        int promptScale = System.Math.Max(1, System.Math.Min(3, viewport.Width / 165));
        DrawCenteredText(spriteBatch, pixel, title, viewport.Width,
            viewport.Height / 2 - 7 * titleScale, titleScale, titleColor);
        DrawCenteredText(spriteBatch, pixel, prompt, viewport.Width,
            viewport.Height / 2 + 24, promptScale, Color.White);
    }

    private static Rectangle[] BuildTextGeometry(string text)
    {
        List<Rectangle> runs = new();
        for (int index = 0; index < text.Length; index++)
        {
            if (!Glyphs.TryGetValue(text[index], out string[] rows)) continue;
            AddGlyphGeometry(runs, rows, index * 6);
        }
        return runs.ToArray();
    }

    private static void AddGlyphGeometry(List<Rectangle> runs, string[] rows, int x)
    {
        for (int row = 0; row < rows.Length; row++)
        {
            AddRowGeometry(runs, rows[row], x, row);
        }
    }

    private static void AddRowGeometry(List<Rectangle> runs, string row, int x, int y)
    {
        int column = 0;
        while (column < row.Length)
        {
            if (row[column] != '1')
            {
                column++;
                continue;
            }

            int start = column;
            while (column < row.Length && row[column] == '1') column++;
            runs.Add(new Rectangle(x + start, y, column - start, 1));
        }
    }

    private static void DrawCenteredText(SpriteBatch spriteBatch, Texture2D pixel,
        PixelText text, int viewportWidth, int y, int scale, Color color)
    {
        int x = (viewportWidth - (text.Length * 6 - 1) * scale) / 2;
        foreach (Rectangle run in text.Geometry)
        {
            spriteBatch.Draw(pixel, new Rectangle(x + run.X * scale, y + run.Y * scale,
                run.Width * scale, scale), color);
        }
    }
}
