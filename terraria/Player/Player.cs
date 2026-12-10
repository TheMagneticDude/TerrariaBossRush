using terraria.Networking;
using System;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

using MonoGameLibrary.Graphics;

using terraria.Hotbar;
using terraria.Combat;
using terraria.StateMachines;
using terraria.Weapons;
using terraria.Collision;
using terraria.UI;
using terraria.Players.States;

using static terraria.Constants;

namespace terraria.Players;

public class Player : IPlayer
{
    public enum PlayerState
    {
        Idle,
        Walk,
        Jump,
        Fall,
        UseItem
    }

    private PlayerHotbar _hotbar;
    public PlayerHotbar Hotbar
    {
        get { return _hotbar; }
    }

    public Vector2 Position { get; set; }
    public Vector2 Velocity { get; set; }

    public ICollider Hitbox {get; set;}
    public ICollider SpecialHitbox { get; }

    internal AnimatedSprite Sprite { get; private set; }

    internal int JumpsUsed { get; set; }
    public bool IsGrounded { get; set; }
    private PlayerMovementEffects _blockContactEffect;

    public PlayerInput Input { get; private set; }

    private readonly TextureAtlas _atlas;
    private readonly StateMachine<PlayerState> _stateMachine;

    public IWeapon EquippedWeapon => _equippedWeapon;

    // Player physics values.
    private const float _movementSpeed = 5f;
    internal const float JumpStrength = -16f;
    private const float _honeySpeedModifier = 0.5f;
    private const int _hazardContactDamage = 10;
    private bool _isTouchingHoney;

    private bool _facingRight = true;

    public bool FacingRight
    {
        get { return _facingRight; }
    }

    // Weapon stuff.
    private IWeapon _equippedWeapon;
    private readonly HealthComponent _health = new HealthComponent(TerrariaStats.PlayerHealth);
    private readonly ManaComponent _mana = new ManaComponent(TerrariaStats.PlayerMana);
    private readonly PlayerBuffs _buffs = new PlayerBuffs();

    public int CurrentHealth => _health.CurrentHealth;
    public int MaxHealth => _health.MaxHealth;

    public int CurrentMana => _mana.CurrentMana;
    public int MaxMana => _mana.MaxMana;
    public bool IsDead => _health.IsDead;
    public bool HasSwiftness => _buffs.HasSwiftness;
    public Player(TextureAtlas atlas, PlayerHotbar hotbar, PlayerInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        _atlas = atlas;
        _hotbar = hotbar;
        Input = input;

        Position = new Vector2(400, 500);
        Velocity = new Vector2(0, 0);

        // State machine init.
        _stateMachine = new StateMachine<PlayerState>();
        _stateMachine.AddState(PlayerState.Idle, new IdleState(this));
        _stateMachine.AddState(PlayerState.Walk, new WalkState(this));
        _stateMachine.AddState(PlayerState.Jump, new JumpState(this));
        _stateMachine.AddState(PlayerState.Fall, new FallState(this));
        _stateMachine.AddState(PlayerState.UseItem, new UseItemState(this));
        _stateMachine.ChangeState(PlayerState.Idle);

        _hotbar.SelectSlot(0, this);

        Hitbox = new CapsuleCollider(
        Position,
        Sprite.Width/2f,
        MathF.Max(0f, Sprite.Height - Sprite.Width)
        );

        SpecialHitbox = new RectangularCollider(
        Position,
        Hitbox.BoundingBox.Width,
        Hitbox.BoundingBox.Height + 1f
        );
    }
    
    public void ChangePlayerHotbar(PlayerHotbar hb)
    {
        _hotbar = hb;
    }

    private void HandleToggleDebugInput()
    {
        //show hitboxes (same keybind as minecraft lol)
        if (Input.IsPressed(KeyAction.TriggerDebug) && Input.IsNewPress(KeyAction.ShowHitboxes))
        {
            DEBUG.ShowHitboxes = !DEBUG.ShowHitboxes;
        }
    }

    public void SetBlockContactEffect(PlayerMovementEffects effect)
    {
        _blockContactEffect = effect;
        
    }

    private void ApplyBlockContactEffect()
    {
        _isTouchingHoney = _blockContactEffect == PlayerMovementEffects.Slowed;

        if (_blockContactEffect == PlayerMovementEffects.Burning)
        {
            TakeDamage(_hazardContactDamage);
        }
        _blockContactEffect = PlayerMovementEffects.None;
    }

    public void TakeDamage(int damage)
    {
        if (_health.TakeDamage(damage))
        {
            System.Diagnostics.Debug.WriteLine(
                $"Health: {CurrentHealth}/{MaxHealth}");
        }
    }

    public bool ReceiveHit(AttackDefinition attack) => _health.ReceiveHit(attack);

    public void Heal(int amount)
    {
        _health.Heal(amount);
    }

    public void RestoreMana(int amount)
    {
        _mana.RestoreMana(amount);
    }
    public bool UseMana(int amount)
    {
        return _mana.UseMana(amount);
    }
    private void HandleHotbarInput()
    {
        for (int slot = 0; slot < Math.Min(10, _hotbar.Count); slot++)
        {
            if (!Input.IsNewPress((KeyAction)((int)KeyAction.SelectSlot1 + slot)))
            {
                continue;
            }

            _hotbar.SelectSlot(slot, this);
            break;
        }

        if (Input.IsNewPress(KeyAction.hotbarScrollLeft))
        {
            _hotbar.SelectSlot(_hotbar.SelectedSlot - 1, this);
        }

        if (Input.IsNewPress(KeyAction.hotbarScrollRight))
        {
            _hotbar.SelectSlot(_hotbar.SelectedSlot + 1, this);
        }

        if (Input.IsNewPress(KeyAction.UseItem) && _hotbar.SelectedEntry is ItemHotbarEntry)
        {
            _hotbar.UseSelected(this);
        }
    }

    public void Swiftness(float duration)
    {
        _buffs.Swiftness(duration);
    }

    internal void Jump()
    {
        Velocity = new Vector2(Velocity.X, JumpStrength);
        IsGrounded = false;
        JumpsUsed++;
    }
    

    public void Update(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);

        Utils.MousePos = Input.GetCursorPos().ToVector2();
        _health.Update(gameTime);
        _buffs.Update(gameTime);

        HandleHealthInput();
        if (Input.IsNewPress(KeyAction.Reset))
        {
            ResetVitals();
        }

        if (Input.IsNewPress(KeyAction.TakeDamage))
        {
            TakeDamage(10);
        }

        // Temporary death behavior to stop movement
        if (IsDead)
        {
            Velocity = Vector2.Zero;
            return;
        }
        _hotbar.Update(gameTime, this);

        HandleHotbarInput();
        HandleToggleDebugInput();

        UpdateColliders();
        UpdateWeapon(gameTime);

        ApplyBlockContactEffect();

        ApplyPhysics();

        UpdateColliders();

        UpdateAnimation(gameTime);
    }

    internal void ResetVitals()
    {
        _health.Reset();
        _mana.Reset();
    }

    private void HandleHealthInput()
    {
        if (Input.IsNewPress(KeyAction.Reset))
        {
            _health.Reset();
        }

        if (Input.IsNewPress(KeyAction.TakeDamage))
        {
            TakeDamage(10);
        }
    }

    private void UpdateWeapon(GameTime gameTime)
    {
        if (_equippedWeapon != null && Input.IsNewPress(KeyAction.Attack))
        if (_hotbar.SelectedEntry is WeaponHotbarEntry && _equippedWeapon != null 
        && Input.IsNewPress(KeyAction.Attack))
        {
            bool canAttack = !_equippedWeapon.IsAttacking;

            if (canAttack && _equippedWeapon is IManaWeapon manaWeapon)
            {
                canAttack = UseMana(manaWeapon.ManaCost);
            }
            if (canAttack)
            {
                _equippedWeapon.Attack(Position, _facingRight, Input.GetCursorPos());
                _stateMachine.ChangeState(PlayerState.UseItem);
            }
        }

        if (_equippedWeapon != null)
        {
            _equippedWeapon.Update(gameTime, _facingRight);
        }
    }

    private void UpdateColliders()
    {
        Hitbox.Update(Position);
        SpecialHitbox.Update(Position);
    }

    private void UpdateAnimation(GameTime gameTime)
    {
        _stateMachine.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
        // Movement states can change facing; use the same final pose as Draw.
        _equippedWeapon?.UpdateHitbox(Position, _facingRight);
        Sprite.Update(gameTime);
    }

    private void ApplyPhysics()
    {
        Velocity = new Vector2(Velocity.X, Velocity.Y + Gravity);
    }

    internal void HandleHorizontalMovement()
    {
        float componentX =
            (Input.IsPressed(KeyAction.MoveRight) ? 1f : 0f) -
            (Input.IsPressed(KeyAction.MoveLeft) ? 1f : 0f);

        Velocity = new Vector2(componentX * _movementSpeed * _buffs.MovementMultiplier *
        (_isTouchingHoney ? _honeySpeedModifier : 1f), Velocity.Y);

        if (Velocity.X > 0)
        {
            _facingRight = true;
        }
        else if (Velocity.X < 0)
        {
            _facingRight = false;
        }
    }

    public void EquipWeapon(IWeapon weapon)
    {
        _equippedWeapon = weapon;
    }

    public void UnequipWeapon()
    {
        _equippedWeapon = null;
    }

    public void Draw(SpriteBatch spriteBatch)
    {

        if (DEBUG.ShowHitboxes) {Hitbox.DrawDebug(spriteBatch); SpecialHitbox.DrawDebug(spriteBatch);}

        SpriteEffects effect =
            _facingRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        HitFlash.Draw(spriteBatch, Sprite, Position, _health.IsHitFlashing, _health.Effects.Tint(Sprite.Color), effect);

        if (_equippedWeapon != null)
        {
            _equippedWeapon.Draw(spriteBatch, Position, _facingRight);
        }

        _hotbar.Draw(spriteBatch, this);
    }

    internal CoopPlayerPose CaptureCoopPose()
    {
        var weapon = _equippedWeapon as Weapon;
        Vector2 aim = weapon?.AimDirection ?? Vector2.Zero;
        int attackId = 0;
        if (weapon != null)
        {
            attackId = weapon.AttackId;
        }
        return new(Position.X, Position.Y, Enum.Parse<PlayerState>(AnimationName), FacingRight, CurrentHealth,
            CurrentMana, Hotbar.SelectedSlot, _health.IsHitFlashing, weapon?.IsAttacking ?? false,
            weapon?.AttackTimer ?? 0f, weapon?.Rotation ?? 0f, aim.X, aim.Y, _health.Effects.CaptureVisualState(), attackId);
    }

    internal void ApplyCoopPose(CoopPlayerPose pose)
    {
        if (!Enum.IsDefined(pose.Animation) || pose.Slot < 0 || pose.Slot >= Hotbar.Count)
            return;

        ApplyRemotePose(new Vector2(pose.X, pose.Y), pose.Animation.ToString(), pose.Right);
        _health.ApplyReplica(pose.Health, pose.HitFlash, pose.Effects);
        _mana.ApplyReplica(pose.Mana);
        if (Hotbar.SelectedSlot != pose.Slot)
            Hotbar.SelectSlot(pose.Slot, this);

        if (_equippedWeapon is Weapon weapon)
        {
            weapon.ApplyReplica(pose.Attacking, pose.AttackTime, pose.Rotation, new Vector2(pose.AimX, pose.AimY), pose.AttackId);
            weapon.UpdateHitbox(Position, FacingRight);
        }
    }

    internal string AnimationName { get; private set; }

    internal void SetAnimation(string name)
    {
        AnimationName = name;
        Sprite = _atlas.CreateAnimatedSprite(name);
    }

    internal void ApplyRemotePose(Vector2 position, string animationName, bool facingRight)
    {
        Position = position;
        UpdateColliders();
        _facingRight = facingRight;
        if (AnimationName != animationName)
        {
            SetAnimation(animationName);
        }
    }

    internal void AdvanceRemoteAnimation(GameTime gameTime) => Sprite.Update(gameTime);

    internal void ChangeState(PlayerState state) => _stateMachine.ChangeState(state);
}
