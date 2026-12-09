using terraria.Networking;
using terraria.Collision;
using terraria.Combat;
using terraria.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary.Graphics;
using terraria.Entity;
using terraria.Hitboxes;
using System;

using terraria.Bosses.States;
using MonoGameLibrary;

namespace terraria.Bosses;

public class EyeOfCthulhu : IBoss, IAuthoredCombatHitbox
{
    public HealthComponent Health { get; } = new(TerrariaStats.EyeHealth, invulnerabilityDuration: 0f);
    public int ContactDamage => Health.CurrentHealth <= Health.MaxHealth / 2
        ? TerrariaStats.EyeSecondFormContact : TerrariaStats.EyeContact;
    private readonly RotatedRectangleCollider _hitbox = new(Vector2.Zero, 1f, 1f);

    private readonly RectangleHitbox _profileHitbox = new("Bosses/Cthulhu");

    RectangleHitbox IAuthoredCombatHitbox.CombatHitbox => CombatHitbox;

    private RectangleHitbox CombatHitbox => _profileHitbox.ForSprite(_sprite, Position, _facingRight, Rotation);

    public Vector2 Position { get; set; }
    public Vector2 Velocity {get; set;}
    public Vector2 Acceleration {get; set;}
    public Vector2 JerkDamping {get; set;}//drag force on acceleration
    public Vector2 Drag {get; set;}

    public Vector2 TargetPos {get;set;}
    public float Rotation { get; set; }
    public IEntity Target { get; set; }
    public ICollider Hitbox
    {
        get
        {
            // Position is the shared center for rendering and collision resolution.
            _hitbox.Width = _sprite.Width;//make eye hitbox square
            _hitbox.Height = _sprite.Width;
            _hitbox.Rotation = Rotation;
            _hitbox.Update(Position);
            return _hitbox;
        }
    }
    public bool IsGrounded { get; set; }
    private float targetRotation;

    private AnimatedSprite _sprite;

    private TextureAtlas _atlas;

    private IBossState _state;

    private uint _movementSpeed = 20;

    private bool _facingRight = true;


    public void ChangeState(IBossState newState)
    {
        _state = newState;
        _state.Enter();
    }

    public EyeOfCthulhu(AnimatedSprite sprite, TextureAtlas atlas, IEntity target = null)
    {
        _sprite = sprite;
        _atlas = atlas;
        Position = new Vector2(1100, 600);
        Velocity = new Vector2(0, 0); 
        Drag = new Vector2(0.2f,0.2f);
        JerkDamping = new Vector2(0.002f,0.002f);
        Target = target;

        _sprite.CenterOrigin();

        ChangeState(new CthulhuNormalState(this));
    }

    private string _animationName = "cthulhu-phase-1";

    internal CoopBossPose CaptureCoopPose() =>
        new(Position.X, Position.Y, Health.CurrentHealth, Health.IsHitFlashing,
            _animationName == "cthulhu-phase-2", _facingRight, Rotation, Health.Effects.CaptureVisualState());

    internal void ApplyCoopPose(CoopBossPose pose)
    {
        Position = new Vector2(pose.X, pose.Y);
        Health.ApplyReplica(pose.Health, pose.HitFlash, pose.Effects);
        _facingRight = pose.Right;
        Rotation = pose.Rotation;
        string animation = pose.AltAnimation ? "cthulhu-phase-2" : "cthulhu-phase-1";
        if (_animationName != animation)
            SetAnimation(animation);
    }

    internal void AdvanceCoopAnimation(GameTime gameTime) => _sprite.Update(gameTime);

    public void SetAnimation(string animationName)
    {
        _animationName = animationName;
        _sprite.Animation = _atlas.GetAnimation(animationName);
    }


    public void Update(GameTime gameTime)
    {
        if (Health.IsDead) return;
        Health.Update(gameTime);
        if (Health.IsDead) return;
        if (Target != null)
        {
            TargetPos = Target.Position;
        }
        _state.Update(gameTime);
        _sprite.Update(gameTime);
        
        
        HandleMovement();
    }

    public void HandleAttack(GameTime gameTime)
    {
            RunToPosition(TargetPos);
            DashToPosition(TargetPos);
    }

    public void HandleRotation()
    {
        Vector2 direction = TargetPos - Position;
        direction.Normalize();
        if (direction != Vector2.Zero)
        {
            targetRotation = (float)Math.Atan2(direction.Y, direction.X) - MathHelper.PiOver2;

            float angleDifference = MathHelper.WrapAngle(targetRotation - Rotation);

            float turnSpeed = 0.05f;

            Rotation += angleDifference * turnSpeed;
            //wrap bounds
            Rotation = MathHelper.WrapAngle(Rotation);
        }
    }

    public void HandleMovement()
    {
        
        
        Velocity += Acceleration;
        // RoomManager applies velocity and resolves world collisions.
        
        

        Velocity = CalcDrag(Velocity, Drag);
        Acceleration = CalcDrag(Acceleration, JerkDamping);

        if (Velocity.X > 0) _facingRight = true;
        else if (Velocity.X < 0) _facingRight = false;

    }

    public Vector2 CalcDrag(Vector2 vel, Vector2 drag)
    {
        return new Vector2(HandleDragComponent(vel.X, drag.X), HandleDragComponent(vel.Y, drag.Y));
    }

    public float HandleDragComponent(float velComp, float dragComp)
    {
        if (Math.Abs(velComp) <= dragComp)
        {
            return 0;
        }

        if (velComp > 0)
        {
            velComp -= dragComp;
        }
        else
        {
            velComp += dragComp;
        }
        return velComp;
    }

    public void RunToPosition(Vector2 TargetPosition)
    {
        Vector2 direction = TargetPosition - Position;
        float epsilon = 10f;
        if (direction.Length() > epsilon)
        {
            direction.Normalize();

            float accelerationForce = 5f * TerrariaStats.BossMoveSpeedMultiplier; 
            Velocity = direction * accelerationForce;
        }
        else
        {
            Acceleration = Vector2.Zero;
        }
    }



    public void DashToPosition(Vector2 TargetPosition)
    {
        Vector2 direction = TargetPosition - Position;
        
        direction.Normalize(); 
        Velocity = direction * _movementSpeed * TerrariaStats.BossChargeSpeedMultiplier;
        
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        if (Health.IsDead) return;
        _sprite.CenterOrigin();
        SpriteEffects effect = _facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        HitFlash.Draw(spriteBatch, _sprite, Position, Health.IsHitFlashing, Health.Effects.Tint(_sprite.Color), effect, Rotation);
        if (DEBUG.ShowHitboxes)
        {
            if (CombatHitbox is RectangleHitbox authoredHitbox)
                authoredHitbox.DrawDebug(spriteBatch);
            else
                Hitbox.DrawDebug(spriteBatch);
        }
    }
}
