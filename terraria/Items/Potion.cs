
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using terraria.Players;

namespace terraria.Items;

public abstract class Potion : IItem
{
    private const float DisplayDuration = 0.5f;

    private readonly Texture2D _texture;
    private readonly float _cooldownDuration;
    private float _displayTimer;
    private float _cooldownTimer;

    protected Potion(Texture2D texture, float cooldownDuration)
    {
        ArgumentNullException.ThrowIfNull(texture);

        _texture = texture;
        _cooldownDuration = cooldownDuration;
    }

    public abstract string Name { get; }

    public bool IsActive { get; private set; }

    public bool IsOnCooldown => _cooldownTimer > 0f;

    public float CooldownProgress => _cooldownTimer / _cooldownDuration;

    public void Use(IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(player);

        if (IsOnCooldown)
        {
            return;
        }

         if (!ApplyEffect(player))
        {
            return;
        }

        IsActive = true;
        _displayTimer = DisplayDuration;
        _cooldownTimer = _cooldownDuration;
    }

    protected virtual bool ApplyEffect(IPlayer player)
    {
        return true;
    }

    protected virtual void PotUseDone(IPlayer player)
    {
    }

    public void Update(GameTime gameTime, IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        ArgumentNullException.ThrowIfNull(player);

        float elapsed = (float)gameTime.ElapsedGameTime.TotalSeconds;

        if (IsActive)
        {
            _displayTimer -= elapsed;

            if (_displayTimer <= 0f)
            {
                IsActive = false;
                PotUseDone(player);
            }
        }

        if (IsOnCooldown)
        {
            _cooldownTimer -= elapsed;

            if (_cooldownTimer < 0f)
            {
                _cooldownTimer = 0f;
            }
        }
    }

    public void Draw(SpriteBatch spriteBatch, IPlayer player)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(player);

        if (!IsActive)
        {
            return;
        }

        Vector2 offset;

        if (player.FacingRight)
        {
            offset = new Vector2(26, 22);
        }
        else
        {
            offset = new Vector2(-2, 22);
        }

        Vector2 position = player.Position + offset;

        spriteBatch.Draw(
            _texture,
            position,
            null,
            Color.White,
            0f,
            new Vector2(_texture.Width / 2f, _texture.Height / 2f),
            1f,
            SpriteEffects.None,
            0f
        );
    }

    public void DrawIcon(SpriteBatch spriteBatch, Rectangle slot)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);

        spriteBatch.Draw(
            _texture,
            new Vector2(slot.Center.X, slot.Center.Y),
            null,
            Color.White,
            0f,
            new Vector2(_texture.Width / 2f, _texture.Height / 2f),
            1f,
            SpriteEffects.None,
            0f
        );
    }

}