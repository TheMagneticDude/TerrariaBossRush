using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using terraria.Bosses;
using terraria.Combat;
using terraria.Inventory;
using terraria.Networking;
using terraria.Players;
using terraria.Projectiles;
using terraria.Rooms;
using terraria.World;
using MonoGameLibrary.Input;

namespace terraria;

internal sealed class CoopMatch
{
    private readonly MultiplayerRole _role;
    private readonly CoopExchange _exchange;
    private readonly PlayerInput _localInput;
    private readonly PlayerInput _guestInput;
    private readonly CombatManager _combat;
    private readonly byte[] _presses = new byte[CoopInput.Actions.Length];
    private readonly byte[] _consumedPresses = new byte[CoopInput.Actions.Length];
    private readonly Texture2D[] _shotTextures;
    private CoopInput _guestControls;
    private CoopShot[] _shots = [];
    private int _roomRevision;
    private long _tick;
    private long _inputTick;
    private TimeSpan _lastInput;

    public RoomManager Room { get; }
    public BossManager Bosses { get; } = new();
    public ProjectileManager Projectiles { get; } = new();
    public Player Host { get; }
    public Player Guest { get; }
    public Player LocalPlayer => _role == MultiplayerRole.Host ? Host : Guest;
    public Vector2 PreviousCameraPosition { get; }
    public bool Complete { get; private set; }

    public CoopMatch(MultiplayerRole role, CoopExchange exchange, ContentManager content, InputManager inputs,
        PlayerInput localInput, Vector2 previousCameraPosition, WorldHandler worldhandler)
    {
        _role = role;
        _exchange = exchange;
        _localInput = localInput;
        _guestInput = new PlayerInput(inputs);
        _guestControls = new CoopInput(0, false, false, false, 0, 0, new byte[CoopInput.Actions.Length]);
        PreviousCameraPosition = previousCameraPosition;

        Host = PlayerFactory.Create(content, role == MultiplayerRole.Host ? localInput : new PlayerInput(inputs));
        Guest = PlayerFactory.Create(content, _guestInput);
        Room = new RoomManager(new RoomFactory(Host, Projectiles), Bosses, Host, Guest, worldhandler);
        _combat = new CombatManager(Projectiles);
        Room.RoomLoaded += _combat.Clear;
        Room.RoomLoaded += ApplyRoomLoadouts;
        Room.LoadCurrentRoom();

        _shotTextures =
        [
            content.Load<Texture2D>("Weapons/Projectiles/Magic_Dagger"),
            content.Load<Texture2D>("Weapons/Projectiles/WoodenArrow"),
            content.Load<Texture2D>("Weapons/Projectiles/AmethystBolt"),
            content.Load<Texture2D>("Weapons/Projectiles/QueenBeeStinger")
        ];
    }

    private void ApplyRoomLoadouts()
    {
        RoomLoadout.Apply(Host, Room.CurrentStage, Projectiles);
        RoomLoadout.Apply(Guest, Room.CurrentStage, Projectiles);
    }

    public void Update(GameTime gameTime, bool acceptsInput)
    {
        if (_role == MultiplayerRole.Host)
            UpdateHost(gameTime, acceptsInput);
        else
            UpdateGuest(gameTime, acceptsInput);
    }

    private void UpdateHost(GameTime gameTime, bool acceptsInput)
    {
        if (_exchange.TakeInput() is { } input && input.Tick > _guestControls.Tick)
        {
            _guestControls = input;
            _lastInput = gameTime.TotalGameTime;
        }

        uint edges = 0;
        bool restart = false;
        CoopInput controls = _guestControls;
        if (gameTime.TotalGameTime - _lastInput < TimeSpan.FromSeconds(1))
        {
            for (int i = 0; i < _consumedPresses.Length; i++)
            {
                byte count = _guestControls.Presses[i];
                if (count == _consumedPresses[i])
                    continue;

                _consumedPresses[i] = unchecked((byte)(_consumedPresses[i] + 1));
                if (CoopInput.Actions[i] == KeyAction.Reset)
                    restart = true;
                else
                    edges |= 1u << i;
            }
        }
        else
        {
            controls = controls with { Left = false, Right = false, Jump = false };
            Array.Copy(_guestControls.Presses, _consumedPresses, _consumedPresses.Length);
        }
        _guestInput.SetNetworkInput(controls, edges);

        if (Complete)
            return;

        _localInput.GameplayMuted = !acceptsInput;
        try
        {
            if (_localInput.IsNewPress(KeyAction.Reset))
                Guest.ResetVitals();
            else if (Guest.IsDead && restart)
            {
                if (Host.IsDead)
                {
                    Host.ResetVitals();
                    Room.ResetRoom();
                }
                else
                {
                    Room.RespawnPlayer(1);
                }
                Guest.ResetVitals();
            }

            Room.Update(_localInput, gameTime);
            foreach (var boss in Bosses.Bosses)
            {
                boss.Target = Guest.IsDead || (!Host.IsDead &&
                    Vector2.DistanceSquared(Host.Position, boss.Position) <= Vector2.DistanceSquared(Guest.Position, boss.Position))
                    ? Host : Guest;
            }

            Bosses.UpdateAll(gameTime, Host.Position);
            Host.Update(gameTime);
            Guest.Update(gameTime);
            _combat.Update(gameTime, Host, Bosses.Bosses, Room.WorldMesh, Guest);
        }
        finally
        {
            _localInput.GameplayMuted = false;
        }

        Complete = Room.IsRushComplete;
        _exchange.Publish(new CoopFrame(Room.CurrentStage, Room.Revision, ++_tick, Complete,
            Host.CaptureCoopPose(), Guest.CaptureCoopPose(), Bosses.Bosses.Select(CaptureBoss).ToArray(),
            Projectiles.Projectiles.OfType<Projectile>().Take(256).Select(CaptureShot).ToArray()));
    }

    private void UpdateGuest(GameTime gameTime, bool acceptsInput)
    {
        if (acceptsInput)
        {
            for (int i = 0; i < _presses.Length; i++)
            {
                if (_localInput.IsNewPress(CoopInput.Actions[i]))
                    _presses[i]++;
            }
        }

        Vector2 aim = WorldHandler.PixelToWorldSpace(_localInput.GetCursorPos().ToVector2());
        _exchange.Publish(new CoopInput(++_inputTick,
            acceptsInput && _localInput.IsPressed(KeyAction.MoveLeft),
            acceptsInput && _localInput.IsPressed(KeyAction.MoveRight),
            acceptsInput && _localInput.IsPressed(KeyAction.MoveUp), aim.X, aim.Y, (byte[])_presses.Clone()));

        if (_exchange.TakeFrame() is { } frame && frame.Tick > _tick &&
            frame.Stage >= 1 && frame.Stage <= Room.StageCount)
        {
            if (_roomRevision != frame.RoomRevision || Room.CurrentStage != frame.Stage)
            {
                Room.LoadStage(frame.Stage);
                _roomRevision = frame.RoomRevision;
            }

            if (frame.Bosses.Length == Bosses.Bosses.Count)
            {
                _tick = frame.Tick;
                Complete = frame.Complete;
                Host.ApplyCoopPose(frame.Host);
                Guest.ApplyCoopPose(frame.Guest);
                for (int i = 0; i < frame.Bosses.Length; i++)
                    ApplyBoss(Bosses.Bosses[i], frame.Bosses[i]);
                _shots = frame.Shots;
            }
        }

        Host.AdvanceRemoteAnimation(gameTime);
        Guest.AdvanceRemoteAnimation(gameTime);
        foreach (var boss in Bosses.Bosses)
        {
            switch (boss)
            {
                case Slime slime: slime.AdvanceCoopAnimation(gameTime); break;
                case EyeOfCthulhu eye: eye.AdvanceCoopAnimation(gameTime); break;
                case QueenBee bee: bee.AdvanceCoopAnimation(gameTime); break;
            }
        }
    }

    public void DrawProjectiles(SpriteBatch batch)
    {
        if (_role == MultiplayerRole.Host)
        {
            Projectiles.Draw(batch);
            return;
        }

        foreach (var shot in _shots)
        {
            if ((uint)shot.Kind >= _shotTextures.Length)
                continue;

            Texture2D texture = _shotTextures[(int)shot.Kind];
            batch.Draw(texture, new Vector2(shot.X, shot.Y), null, new Color(shot.Tint), shot.Rotation,
                new Vector2(texture.Width / 2f, texture.Height / 2f), shot.Scale, SpriteEffects.None, 0f);
        }
    }

    private static CoopBossPose CaptureBoss(IBoss boss) => boss switch
    {
        Slime slime => slime.CaptureCoopPose(),
        EyeOfCthulhu eye => eye.CaptureCoopPose(),
        QueenBee bee => bee.CaptureCoopPose(),
        _ => throw new InvalidOperationException("Unknown co-op boss.")
    };

    private static void ApplyBoss(IBoss boss, CoopBossPose pose)
    {
        switch (boss)
        {
            case Slime slime: slime.ApplyCoopPose(pose); break;
            case EyeOfCthulhu eye: eye.ApplyCoopPose(pose); break;
            case QueenBee bee: bee.ApplyCoopPose(pose); break;
        }
    }

    private static CoopShot CaptureShot(Projectile projectile) => projectile.CaptureCoopShot(projectile switch
    {
        DaggerProjectile => CoopShotKind.Dagger,
        ArrowProjectile => CoopShotKind.Arrow,
        MagicBoltProjectile => CoopShotKind.Bolt,
        StingerProjectile => CoopShotKind.Stinger,
        _ => throw new InvalidOperationException("Unknown co-op projectile.")
    });
}
