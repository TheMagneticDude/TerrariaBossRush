#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Gum.Forms.Controls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MonoGameLibrary.Graphics;

namespace terraria.Hitboxes;

internal sealed class HitboxEditor
{
    private const int SidebarWidth = 420;
    private readonly Texture2D _pixel;
    private readonly SpriteCatalog _catalog;
    private readonly Dictionary<string, SpriteCatalog.Entry> _entries;
    private readonly List<HitboxRectangle> _rectangles = new();
    private readonly TextBox _profileId;
    private readonly Button _profileMode;
    private readonly Label _selection = new();
    private readonly Label _status = new();
    private readonly Label _count = new();

    private SpriteCatalog.Entry _selected;
    private IReadOnlyList<TextureRegion> _frames;
    private int _frame;
    private MouseState _previousMouse;
    private Point? _dragStart;
    private Rectangle _draft;
    private bool _dirty;
    private bool _editFrame;

    public HitboxEditor(ContentManager content, Texture2D pixel, Action back)
    {
        _pixel = pixel;
        _catalog = new SpriteCatalog(content);
        _entries = _catalog.List().OrderBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(entry => entry.Id);

        Root = new StackPanel { X = 20, Y = 16, Spacing = 6, IsVisible = false };
        Root.AddToRoot();

        Root.AddChild(new Label { Text = "Enemy Hitbox Editor" });
        AddButton(Root, "Back to Main Menu", back);
        Root.AddChild(new Label { Text = "Enemy sprites and animations" });

        var assets = new ScrollViewer { Width = SidebarWidth - 40, Height = 200 };
        Root.AddChild(assets);
        foreach (SpriteCatalog.Entry entry in _entries.Values)
        {
            assets.AddChild(CreateButton(entry.Id, () => ChooseSprite(entry)));
        }

        Root.AddChild(_selection);
        AddButton(Root, "Next Frame", NextFrame);
        _profileMode = CreateButton("Edit Per-Frame Hitboxes", ToggleFrameEditing);
        Root.AddChild(_profileMode);
        Root.AddChild(new Label { Text = "Profile ID" });
        _profileId = new TextBox { Width = SidebarWidth - 40, Height = 30 };
        Root.AddChild(_profileId);
        AddButton(Root, "Open Profile", Open);
        AddButton(Root, "Save Profile", Save);
        AddButton(Root, "Undo Rectangle", Undo);
        AddButton(Root, "Clear Rectangles", Clear);
        Root.AddChild(_count);
        Root.AddChild(_status);

        if (_entries.TryGetValue("Bosses/QueenBee.xml#queen-bee-idle", out SpriteCatalog.Entry queenBee))
        {
            ChooseSprite(queenBee);
        }
        else
        {
            _status.Text = _entries.Count > 0 ? "Pick a sprite to start." : "No enemy sprites found.";
        }
    }

    public StackPanel Root { get; }
    private TextureRegion CurrentFrame => _frames?[_frame];

    public void ResetPointer()
    {
        _previousMouse = Mouse.GetState();
        _dragStart = null;
    }

    public void Update(Viewport viewport)
    {
        MouseState mouse = Mouse.GetState();
        if (_frames != null && TryGetPreview(viewport, out Rectangle canvas, out Vector2 center, out float scale))
        {
            bool pressed = mouse.LeftButton == ButtonState.Pressed;
            Point point = ToLocal(mouse.Position, canvas, center, scale);
            if (pressed && _previousMouse.LeftButton == ButtonState.Released && canvas.Contains(mouse.Position))
            {
                _dragStart = point;
            }

            if (_dragStart is Point start)
            {
                _draft = new Rectangle(Math.Min(start.X, point.X), Math.Min(start.Y, point.Y),
                    Math.Abs(point.X - start.X), Math.Abs(point.Y - start.Y));

                if (!pressed)
                {
                    if (_draft.Width > 0 && _draft.Height > 0)
                    {
                        _rectangles.Add(new HitboxRectangle(_draft.X, _draft.Y, _draft.Width, _draft.Height));
                        _dirty = true;
                        UpdateCount();
                    }

                    _dragStart = null;
                }
            }
        }

        _previousMouse = mouse;
    }

    public void Draw(SpriteBatch batch, Viewport viewport)
    {
        if (!TryGetPreview(viewport, out Rectangle canvas, out Vector2 center, out float scale))
        {
            return;
        }

        batch.Begin(samplerState: SamplerState.PointClamp);
        batch.Draw(_pixel, canvas, new Color(22, 28, 36));
        TextureRegion region = CurrentFrame;
        if (region != null)
        {
            region.Draw(batch, center, Color.White, 0f, new Vector2(region.Width, region.Height) / 2f,
                scale, SpriteEffects.None, 0f);

            foreach (HitboxRectangle rectangle in _rectangles)
            {
                DrawRectangle(batch, rectangle.Bounds, canvas, center, scale, Color.LimeGreen);
            }

            if (_dragStart.HasValue)
            {
                DrawRectangle(batch, _draft, canvas, center, scale, Color.Gold);
            }
        }

        batch.End();
    }

    private bool TryGetPreview(Viewport viewport, out Rectangle canvas, out Vector2 center, out float scale)
    {
        canvas = new Rectangle(SidebarWidth, 20, viewport.Width - SidebarWidth - 20, viewport.Height - 40);
        center = canvas.Center.ToVector2();
        scale = 1f;
        if (canvas.Width <= 32 || canvas.Height <= 32)
        {
            return false;
        }

        TextureRegion region = CurrentFrame;
        if (region != null)
        {
            float fit = Math.Min((canvas.Width - 32f) / region.Width, (canvas.Height - 32f) / region.Height);
            scale = fit >= 1f ? Math.Min(8f, MathF.Floor(fit)) : fit;
        }

        return true;
    }

    private static Point ToLocal(Point screen, Rectangle canvas, Vector2 center, float scale)
    {
        int x = Math.Clamp(screen.X, canvas.Left, canvas.Right);
        int y = Math.Clamp(screen.Y, canvas.Top, canvas.Bottom);
        return new Point((int)MathF.Round((x - center.X) / scale), (int)MathF.Round((y - center.Y) / scale));
    }

    private void DrawRectangle(SpriteBatch batch, Rectangle local, Rectangle canvas, Vector2 center,
        float scale, Color color)
    {
        int x = (int)MathF.Round(center.X + local.Left * scale);
        int y = (int)MathF.Round(center.Y + local.Top * scale);
        int width = (int)MathF.Round(center.X + local.Right * scale) - x;
        int height = (int)MathF.Round(center.Y + local.Bottom * scale) - y;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        DrawClipped(batch, new Rectangle(x, y, width, height), canvas, color * 0.22f);
        DrawClipped(batch, new Rectangle(x, y, width, 1), canvas, color);
        DrawClipped(batch, new Rectangle(x, y + height - 1, width, 1), canvas, color);
        DrawClipped(batch, new Rectangle(x, y, 1, height), canvas, color);
        DrawClipped(batch, new Rectangle(x + width - 1, y, 1, height), canvas, color);
    }

    private void DrawClipped(SpriteBatch batch, Rectangle rectangle, Rectangle canvas, Color color)
    {
        Rectangle clipped = Rectangle.Intersect(rectangle, canvas);
        if (clipped.Width > 0 && clipped.Height > 0)
        {
            batch.Draw(_pixel, clipped, color);
        }
    }

    private void ChooseSprite(SpriteCatalog.Entry entry)
    {
        bool sameProfile = !_editFrame && _selected != null && DefaultId(_selected) == DefaultId(entry);
        if (!sameProfile && !CanChangeProfile())
            return;

        if (!Select(entry))
            return;

        if (!sameProfile)
        {
            SetFrameEditing(_editFrame && _frames.Count > 1);
            LoadSelectedProfile();
        }
    }

    private bool CanChangeProfile()
    {
        if (!_dirty || _rectangles.Count == 0)
            return true;

        _status.Text = "Save or clear these rectangles before changing profiles.";
        return false;
    }

    private void ToggleFrameEditing()
    {
        if (_frames?.Count is not > 1)
        {
            _status.Text = "Pick an animation with multiple frames.";
            return;
        }

        if (!CanChangeProfile())
            return;

        SetFrameEditing(!_editFrame);
        LoadSelectedProfile();
    }

    private void SetFrameEditing(bool editFrame)
    {
        _editFrame = editFrame;
        _profileMode.Text = editFrame ? "Edit Shared Hitbox" : "Edit Per-Frame Hitboxes";
    }

    private void LoadSelectedProfile()
    {
        _profileId.Text = _editFrame ? HitboxProfiles.FrameId(_selected.Id, _frame) : DefaultId(_selected);
        _rectangles.Clear();
        _dragStart = null;
        _dirty = false;
        UpdateCount();
        _status.Text = _editFrame ? "Draw and save rectangles for this frame." :
            "Drag on the preview to add a rectangle.";
        Open(missingIsError: false);
    }

    private bool Select(SpriteCatalog.Entry entry)
    {
        IReadOnlyList<TextureRegion> frames;
        try
        {
            frames = _catalog.Load(entry);
        }
        catch (Exception exception) when (exception is ContentLoadException or IOException or KeyNotFoundException
            or InvalidOperationException or InvalidCastException or FormatException or System.Xml.XmlException)
        {
            _status.Text = $"Unable to open {entry.Id}.";
            return false;
        }

        if (frames.Count == 0)
        {
            _status.Text = "This animation has no frames.";
            return false;
        }

        _selected = entry;
        _frames = frames;
        _frame = 0;
        _dragStart = null;
        UpdateSelection();
        _status.Text = "Drag on the preview to add a rectangle.";
        return true;
    }

    private static string DefaultId(SpriteCatalog.Entry entry) =>
        entry.Animated ? entry.Asset[..^4] : entry.Id;

    private void Open()
    {
        if (CanChangeProfile())
            Open(missingIsError: true);
    }

    private void Open(bool missingIsError)
    {
        string id = _profileId.Text?.Trim() ?? "";
        HitboxProfile profile = HitboxProfiles.Find(id);
        if (profile == null)
        {
            if (HitboxProfiles.LoadError != null || missingIsError)
            {
                _status.Text = HitboxProfiles.LoadError ?? "No saved profile has that ID.";
            }

            return;
        }

        if (!_entries.TryGetValue(profile.Sprite, out SpriteCatalog.Entry entry) || !Select(entry))
        {
            _status.Text = "The saved preview sprite could not be opened.";
            return;
        }

        _profileId.Text = id;
        _frame = Math.Min(profile.Frame, _frames.Count - 1);
        SetFrameEditing(_frames.Count > 1 && id == HitboxProfiles.FrameId(_selected.Id, _frame));
        _rectangles.Clear();
        _rectangles.AddRange(profile.Rectangles);
        _dirty = false;
        UpdateCount();
        UpdateSelection();
        _status.Text = $"Opened {id}.";
    }

    private void Save()
    {
        string id = _profileId.Text?.Trim() ?? "";
        if (_selected == null || id.Length == 0 || _rectangles.Count == 0)
        {
            _status.Text = "Pick a sprite, enter a profile ID, and draw a rectangle.";
            return;
        }

        try
        {
            HitboxProfiles.Save(id, new HitboxProfile(_selected.Id, _frame, _rectangles.ToArray()));
            _dirty = false;
            _status.Text = $"Saved {id} to HitboxProfiles.json.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _status.Text = exception.Message;
        }
    }

    private void NextFrame()
    {
        if (_frames?.Count is not > 1 || (_editFrame && !CanChangeProfile()))
            return;

        _frame = (_frame + 1) % _frames.Count;
        UpdateSelection();
        if (_editFrame)
            LoadSelectedProfile();
    }

    private void Undo()
    {
        if (_rectangles.Count > 0)
        {
            _rectangles.RemoveAt(_rectangles.Count - 1);
            _dirty = true;
            UpdateCount();
        }
    }

    private void Clear()
    {
        _rectangles.Clear();
        _dirty = false;
        UpdateCount();
    }

    private void UpdateCount() => _count.Text = $"Rectangles: {_rectangles.Count}";

    private void UpdateSelection() =>
        _selection.Text = $"{_selected.Name}  ({_frame + 1}/{_frames.Count})";

    private static void AddButton(StackPanel parent, string text, Action onClick) =>
        parent.AddChild(CreateButton(text, onClick));

    private static Button CreateButton(string text, Action onClick)
    {
        var button = new Button { Text = text, Width = SidebarWidth - 40, Height = 28 };
        button.Click += (_, _) => onClick();
        return button;
    }
}
#endif
