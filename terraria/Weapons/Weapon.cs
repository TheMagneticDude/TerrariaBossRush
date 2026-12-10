using System;
using terraria.Combat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;

using terraria.Collision;

namespace terraria.Weapons;

public abstract class Weapon : IWeapon
{
    public ICollider Hitbox { get; protected set; }

    private readonly Func<AttackDefinition> _attackProvider;
    public AttackDefinition AttackData => _attackProvider();
    public int Damage => AttackData.Damage;
    public int AttackId { get; private set; }

    public Texture2D Texture { get; }

    public SoundEffect AttackSound { get; set; }

    public bool IsAttacking { get; protected set; }

    public float AttackDuration { get; protected set; }

    public float Rotation { get; protected set; }

    public float AttackTimer { get; set; }

    protected Weapon(Texture2D texture, float attackDuration = 0.25f, Func<AttackDefinition> attackProvider = null)
    {
        Texture = texture;
        _attackProvider = attackProvider ?? (() => TerrariaStats.WoodenSword);
        AttackDuration = attackDuration;

        IsAttacking = false;
        AttackTimer = 0f;
    }

    protected Weapon(Texture2D texture, float attackDuration, AttackDefinition attack)
        : this(texture, attackDuration, attack != null ? () => attack : null)
    {
    }

    public virtual void Attack(Vector2 playerLocation, bool facingRight)
    {
        if (IsAttacking)
        {
            return;
        }

        AttackId++;
        IsAttacking = true;
        AttackTimer = 0f;
        PlayAttackSound();
    }

    public virtual void Attack(Vector2 playerLocation, bool facingRight, Point cursorPos)
        => Attack(playerLocation, facingRight);

    public virtual void Update(GameTime gameTime, bool facingRight)
    {
        ArgumentNullException.ThrowIfNull(gameTime);
        if (!IsAttacking)
        {
            return;
        }
        AttackTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (AttackTimer >= AttackDuration)
        {
            FinishAttack();
        }
    }

    internal virtual Vector2 AimDirection => Vector2.Zero;

    internal virtual void ApplyReplica(bool attacking, float timer, float rotation, Vector2 aim, int attackId)
    {
        bool startedAttack = attacking && attackId > AttackId;
        AttackId = Math.Max(AttackId, attackId);
        IsAttacking = attacking;
        AttackTimer = MathHelper.Clamp(timer, 0f, AttackDuration);
        Rotation = rotation;

        if (startedAttack)
        {
            PlayAttackSound();
        }
    }

    private void PlayAttackSound()
    {
        if (AttackSound != null)
        {
            AttackSound.Play();
        }
    }

    protected virtual void FinishAttack()
    {
        IsAttacking = false;
        AttackTimer = 0f;
    }

    public abstract void Draw(
        SpriteBatch spriteBatch,
        Vector2 playerLocation,
        bool facingRight);

    public virtual void UpdateHitbox(Vector2 playerLocation, bool facingRight)
    {
    }

    protected static Vector2 GetHandPosition(Vector2 playerPosition, bool facingRight)
    {
        return playerPosition + new Vector2(facingRight ? 22 : 5, 24);
    }
}
