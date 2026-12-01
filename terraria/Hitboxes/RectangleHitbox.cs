using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary.Graphics;
using terraria.Collision;

namespace terraria.Hitboxes;

internal interface IAuthoredCombatHitbox
{
    RectangleHitbox CombatHitbox { get; }
}

internal sealed class RectangleHitbox
{
    private readonly string _defaultId;
    private HitboxProfile _profile;
    private RotatedRectangleCollider[] _parts;

    public RectangleHitbox(string defaultId)
    {
        _defaultId = defaultId;
    }

    public RectangleHitbox ForSprite(AnimatedSprite sprite, Vector2 position,
        bool mirrored = false, float rotation = 0f)
    {
        string animationId = sprite.Animation.AssetId;
        HitboxProfile profile = animationId == null ? null :
            HitboxProfiles.Find(HitboxProfiles.FrameId(animationId, sprite.CurrentFrame))
            ?? HitboxProfiles.Find(animationId);
        profile ??= HitboxProfiles.Find(sprite.Region.AssetId) ?? HitboxProfiles.Find(_defaultId);
        if (profile == null)
            return null;

        if (!ReferenceEquals(_profile, profile))
        {
            _profile = profile;
            _parts = new RotatedRectangleCollider[profile.Rectangles.Length];
            for (int i = 0; i < _parts.Length; i++)
                _parts[i] = new RotatedRectangleCollider(Vector2.Zero, 1f, 1f);
        }

        Matrix transform = Matrix.CreateRotationZ(rotation);
        for (int i = 0; i < _parts.Length; i++)
        {
            HitboxRectangle rectangle = profile.Rectangles[i];
            var offset = new Vector2(rectangle.X + rectangle.Width / 2f,
                rectangle.Y + rectangle.Height / 2f);
            if (mirrored)
                offset.X = -offset.X;

            RotatedRectangleCollider part = _parts[i];
            part.Width = rectangle.Width * sprite.Scale.X;
            part.Height = rectangle.Height * sprite.Scale.Y;
            part.Rotation = rotation;
            part.Position = position + Vector2.Transform(offset * sprite.Scale, transform);
        }

        return this;
    }

    public bool Intersects(ICollider other)
    {
        foreach (RotatedRectangleCollider part in _parts)
        {
            if (part.Intersects(other))
                return true;
        }

        return false;
    }

    public void DrawDebug(SpriteBatch spriteBatch)
    {
        foreach (RotatedRectangleCollider part in _parts)
            part.DrawDebug(spriteBatch, Color.Orange);
    }
}
