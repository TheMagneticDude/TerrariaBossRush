using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Media;
using Microsoft.Xna.Framework.Content;
using MonoGameLibrary.Input;
using terraria.Blocks;
using terraria.Combat;
using terraria.Bosses;
using terraria.Items;
using terraria.Music;
using terraria.Networking;
using terraria.Players;
using terraria.Projectiles;
using terraria.Weapons;
using terraria.World;
using terraria.Rooms;
using terraria.UI;
using static terraria.Constants;
using Microsoft.Xna.Framework.Audio;
#if DEBUG
using terraria.Hitboxes;
#endif

namespace terraria;

internal sealed class GameplayState : IDisposable
{
    private BossManager _bossManager;

    private readonly InputManager _inputManager;
    private Player _player1;
    private readonly PlayerInput _p1Input;
    private Player _secondPlayer;
    private readonly CoopSession _coopSession = new();
    private CoopWorld _coopWorld;
    private RaceWorld _raceWorld;

    private sealed record RaceWorld(
        RoomManager Room, BossManager Bosses, Player Player, ProjectileManager Projectiles,
        CombatManager Combat, Vector2 PreviousCameraPosition, RaceMatch Match)
    {
        public bool RemoteRecorded { get; set; }
        public bool SaveFailed { get; set; }
    }
    private ContentManager _content;

    private sealed record CoopWorld(
        RoomManager Room, BossManager Bosses, Player Host, Player Guest, Vector2 PreviousCameraPosition,
        RemotePlayerInterpolation RemotePlayer);
#if DEBUG
    private PlayerInput _scriptedInput;
    private int _scriptedTick;
#endif

    private MusicPlayer _music;

    private WorldHandler _worldHandler;
    private List<Texture2D> _backgroundTextures;

    private UIManager _uiManager;
    private GumUIManager _gumUIManager;
#if DEBUG
    private GraphicsDevice _graphicsDevice;
    private HitboxEditor _hitboxEditor;
#endif
    private Texture2D _statusEffectPixel;
    private StatusEffectVisuals _statusEffectVisuals;
    private CombatManager _combatManager;
    private RoomManager _roomManager;

    private readonly ProjectileManager _projectileManager = new ProjectileManager();

    private readonly Action _exit;

    public GameplayState(Action exit)
    {
        _exit = exit;
        _inputManager = new InputManager();
        _p1Input = new PlayerInput(_inputManager);
    }

    public void LoadContent(ContentManager content, GraphicsDevice graphicsDevice, Game game, Action onExitGame)
    {
        _content = content;
#if DEBUG
        _graphicsDevice = graphicsDevice;
#endif
        LoadVisuals(content, graphicsDevice);
        LoadEntityTextures(content);
        _bossManager = new BossManager();
        _player1 = PlayerFactory.Create(content, _p1Input, _projectileManager);
#if DEBUG
        if (Array.Exists(Environment.GetCommandLineArgs(), argument => argument == "--test-coop-movement"))
        {
            _scriptedInput = new PlayerInput(_inputManager);
            _secondPlayer = PlayerFactory.Create(content, _scriptedInput, _projectileManager);
        }
#endif
        BossFactory.Instance.TargetPlayer = _player1;
        BossFactory.Instance.Projectiles = _projectileManager;
        StartMusic(content);
        _uiManager = new UIManager(content);
        InitializeRooms();

        _gumUIManager = new GumUIManager(game, _p1Input, onExitGame, _coopSession, ResetCompletedRush);
        _gumUIManager.Initialize();
    }

    private void ResetCompletedRush()
    {
        _roomManager.ResetRoom();
        _player1.ResetVitals();
        _secondPlayer?.ResetVitals();
        _worldHandler.CameraPosition = _player1.Position;
    }

    private void LoadVisuals(ContentManager content, GraphicsDevice graphicsDevice)
    {
        _backgroundTextures = [content.Load<Texture2D>("Background/Forestbackground")];
        _worldHandler = new WorldHandler(WindowWidth, WindowHeight, _backgroundTextures);
        _statusEffectPixel = new Texture2D(graphicsDevice, 1, 1);
        _statusEffectPixel.SetData(new[] { Color.White });
        _statusEffectVisuals = new StatusEffectVisuals(_statusEffectPixel);
    }

    private void LoadEntityTextures(ContentManager content)
    {
        BlockFactory.Instance.LoadAllTextures(content);
        BossFactory.Instance.LoadAllTextures(content);
        ItemFactory.Instance.LoadAllTextures(content);
        ProjectileFactory.Instance.LoadAllTextures(content);
        WeaponFactory.Instance.LoadAllTextures(content, _statusEffectPixel);
    }

    private void InitializeRooms()
    {
        _roomManager = new RoomManager(new RoomFactory(), _bossManager, _player1, _secondPlayer);
        _combatManager = new CombatManager(_projectileManager);
        _roomManager.RoomLoaded += _combatManager.Clear;
        _roomManager.LoadCurrentRoom();
    }

    private void StartMusic(ContentManager content)
    {
        List<Song> playList =
        [
            content.Load<Song>("Music/Overworld/Music-Overworld_Day"),
            content.Load<Song>("Music/Overworld/Music-Overworld_Night"),
            content.Load<Song>("Music/Overworld/Music-Underground"),
        ];

        _music = new MusicPlayer(playList, false, 0.5f);
        _music.Start();
    }

    public void Update(GameTime gameTime)
    {
        

        // Input should update before anything reads it.
        _inputManager.Update(gameTime);
        _p1Input.Update(gameTime);

        _gumUIManager.Update(gameTime,_inputManager);

        UpdateCoopSession();
        UpdateRace(gameTime);
        _music.Update(_gumUIManager.VolumeSetting);

#if DEBUG
        if (_gumUIManager.CurrentScene == UIScene.HitboxEditor)
        {
            _hitboxEditor ??= new HitboxEditor(_content, _statusEffectPixel,
                () => _gumUIManager.ChangeScene(UIScene.StartMenu));
            if (!_hitboxEditor.Root.IsVisible)
            {
                _hitboxEditor.ResetPointer();
                _hitboxEditor.Root.IsVisible = true;
            }

            _hitboxEditor.Update(_graphicsDevice.Viewport);
            return;
        }

        if (_hitboxEditor != null)
        {
            _hitboxEditor.Root.IsVisible = false;
        }
#endif

        if (_raceWorld != null || _gumUIManager.IsGamePaused)
        {
            return;
        }

        if (_coopWorld is { } coop && _coopSession.Role is { } role)
        {
            Player localPlayer = role == CoopRole.Host ? coop.Host : coop.Guest;
            Player remotePlayer = role == CoopRole.Host ? coop.Guest : coop.Host;
            if (_coopSession.TakeRemoteSnapshot() is { } remote)
            {
                coop.RemotePlayer.AddSnapshot(remote, gameTime.TotalGameTime);
            }

            coop.RemotePlayer.ApplyPose(remotePlayer, gameTime.TotalGameTime);
            remotePlayer.AdvanceRemoteAnimation(gameTime);

            coop.Room.ProcessWorldCollisions(localPlayer);
            localPlayer.Update(gameTime);
            _coopSession.PublishPlayerSnapshot(new CoopPositions.PlayerSnapshot(
                localPlayer.Position, localPlayer.AnimationName, localPlayer.FacingRight, gameTime.TotalGameTime));
            _worldHandler.Update(localPlayer.Position);
        }
        else if (_coopWorld == null)
        {
            _roomManager.Update(_p1Input, gameTime);

            _bossManager.UpdateAll(gameTime, _player1.Position);

            // Player may spawn projectiles during this update.
            _player1.Update(gameTime);
#if DEBUG
            if (_scriptedInput != null)
            {
                int phase = _scriptedTick++ % 120;
                _scriptedInput.SetMovement(
                    left: phase >= 60 && phase < 76,
                    right: phase < 16,
                    jump: phase >= 20 && phase < 40);
            }
#endif
            _secondPlayer?.Update(gameTime);
            _combatManager.Update(gameTime, _player1, _bossManager.Bosses, _roomManager.WorldMesh);

            _worldHandler.Update(_player1.Position);

            if (!_player1.IsDead && _roomManager.IsRushComplete)
            {
                _gumUIManager.ChangeScene(UIScene.Victory);
            }
        }
    }

    private void UpdateRace(GameTime gameTime)
    {
        if (_coopSession.Role is not { } role || _coopSession.LocalRace is not { } local)
        {
            if (_raceWorld != null)
                LeaveRace();
            return;
        }

        if (_coopSession.RemoteRace is not { } remote)
            return;

        var race = _raceWorld ?? BeginRace(new RaceMatch(role, local));
        race.Match.Advance(remote);
        if (race.Match.Local.State == RaceState.Running && !_gumUIManager.IsGamePaused)
        {
            race.Room.Update(_p1Input, gameTime);
            race.Bosses.UpdateAll(gameTime, race.Player.Position);
            race.Player.Update(gameTime);
            race.Combat.Update(gameTime, race.Player, race.Bosses.Bosses, race.Room.WorldMesh);
            _worldHandler.Update(race.Player.Position);
            race.Match.UpdateProgress(race.Room.CurrentStage, race.Player.IsDead, race.Room.IsRushComplete);
        }

        if (race.Match.Local != local)
        {
            _coopSession.PublishRace(race.Match.Local);
            if (role == CoopRole.Host && race.Match.Local.State == RaceState.Finished)
                RecordRaceResult(race, race.Match.Local);
        }

        if (role == CoopRole.Host && !race.RemoteRecorded && remote.State == RaceState.Finished)
        {
            race.RemoteRecorded = true;
            RecordRaceResult(race, remote);
        }

        _gumUIManager.SetRaceHud(RaceStatus(race, remote));
    }

    private RaceWorld BeginRace(RaceMatch match)
    {
        var projectiles = new ProjectileManager();
        var player = PlayerFactory.Create(_content, _p1Input, projectiles);
        var bosses = new BossManager();
        var room = new RoomManager(new RoomFactory(player, projectiles), bosses, player);
        var combat = new CombatManager(projectiles);
        room.RoomLoaded += combat.Clear;

        room.LoadCurrentRoom();

        _raceWorld = new RaceWorld(room, bosses, player, projectiles, combat, _worldHandler.CameraPosition, match);
        _worldHandler.CameraPosition = player.Position;
        _p1Input.IsRankedRace = true;
        _gumUIManager.ChangeScene(UIScene.Playing);
        _gumUIManager.GameStarted = true;
        return _raceWorld;
    }

    private void LeaveRace()
    {
        _worldHandler.CameraPosition = _raceWorld.PreviousCameraPosition;
        _raceWorld = null;
        _p1Input.IsRankedRace = false;
        _gumUIManager.SetRaceHud(null);
        _gumUIManager.GameStarted = false;
        if (_gumUIManager.CurrentScene != UIScene.StartMenu)
            _gumUIManager.ChangeScene(UIScene.VersusLobby);
    }

    private static void RecordRaceResult(RaceWorld race, RaceSnapshot result)
    {
        try
        {
            RaceLeaderboard.Record(result);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            race.SaveFailed = true;
        }
    }

    private static string RaceStatus(RaceWorld race, RaceSnapshot remote)
    {
        RaceSnapshot local = race.Match.Local;
        TimeSpan elapsed = race.Match.Elapsed;
        if (local.State == RaceState.Ready)
            return "Waiting for race start...";
        if (local.State == RaceState.Countdown)
            return $"Starting in {Math.Max(1, Math.Ceiling(-elapsed.TotalSeconds))}";

        long ticks = elapsed.Ticks;
        string status = $"{RaceLeaderboard.FormatTime(ticks)}   |   Boss room {local.Stage}/{race.Room.StageCount}" +
            $"\n{local.Username}: {DescribeRaceResult(local)}   |   {remote.Username}: {DescribeRaceResult(remote)}";

        string result = local.ResultAgainst(remote) switch
        {
            RaceResult.LocalWin => $"{local.Username} wins",
            RaceResult.RemoteWin => $"{remote.Username} wins",
            RaceResult.Tie => "Tie",
            RaceResult.NoFinishers => "Neither player finished",
            _ => null
        };

        if (result != null)
            status += $"\n{result}   |   Esc for menu";
        else if (local.IsTerminal)
            status += "\nWaiting for opponent to finish...";

        return race.SaveFailed ? status + "\nCould not save leaderboard." : status;
    }

    private static string DescribeRaceResult(RaceSnapshot result) => result.State switch
    {
        RaceState.Finished => RaceLeaderboard.FormatTime(result.ElapsedTicks),
        RaceState.Died => "DNF",
        _ => $"Room {result.Stage}"
    };

    private void UpdateCoopSession()
    {
        _coopSession.Update();

        if (_coopWorld != null && _coopSession.Role == null)
        {
            _worldHandler.CameraPosition = _coopWorld.PreviousCameraPosition;
            _coopWorld = null;
            if (_gumUIManager.CurrentScene != UIScene.StartMenu)
            {
                _gumUIManager.ChangeScene(UIScene.CoopMenu);
                _gumUIManager.GameStarted = false;
            }
            return;
        }

        if (_coopWorld != null || _coopSession.Role is not { } role ||
            _gumUIManager.CurrentScene != UIScene.CoopMenu)
        {
            return;
        }

        var projectiles = new ProjectileManager();
        var remoteInput = new PlayerInput(_inputManager);
        var hostInput = role == CoopRole.Host ? _p1Input : remoteInput;
        var guestInput = role == CoopRole.Guest ? _p1Input : remoteInput;
        var host = PlayerFactory.Create(_content, hostInput, projectiles);
        var guest = PlayerFactory.Create(_content, guestInput, projectiles);
        var bosses = new BossManager();
        var room = new RoomManager(new RoomFactory(), bosses, host, guest);

        BossFactory.Instance.TargetPlayer = host;
        BossFactory.Instance.Projectiles = projectiles;
        try
        {
            room.LoadCurrentRoom();
        }
        finally
        {
            BossFactory.Instance.TargetPlayer = _player1;
            BossFactory.Instance.Projectiles = _projectileManager;
        }

        _coopWorld = new CoopWorld(room, bosses, host, guest, _worldHandler.CameraPosition,
            new RemotePlayerInterpolation(_coopSession.IsOnline));
        _worldHandler.CameraPosition = role == CoopRole.Host ? host.Position : guest.Position;
        _gumUIManager.ChangeScene(UIScene.Playing);
        _gumUIManager.GameStarted = true;
    }

    public void Draw(GraphicsDevice graphicsDevice, SpriteBatch spriteBatch)
    {
#if DEBUG
        if (_gumUIManager.CurrentScene == UIScene.HitboxEditor)
        {
            graphicsDevice.Clear(new Color(36, 43, 54));
            _hitboxEditor?.Draw(spriteBatch, graphicsDevice.Viewport);
            _gumUIManager.Draw();
            return;
        }
#endif
        graphicsDevice.Clear(Color.CornflowerBlue);

        DrawBackground(spriteBatch);

        if (_gumUIManager.GameStarted)
        {
            var view = GetRenderView();

            spriteBatch.Begin(
                samplerState: SamplerState.PointClamp,
                transformMatrix: _worldHandler.GetTransformMatrix());

            view.Bosses.DrawAll(spriteBatch, _statusEffectVisuals);
            view.FirstPlayer.Draw(spriteBatch);
            view.SecondPlayer?.Draw(spriteBatch);
            view.Projectiles?.Draw(spriteBatch);
            view.Room.Draw(spriteBatch);

            spriteBatch.End();

            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _uiManager.Draw(spriteBatch, view.LocalPlayer, view.Bosses, view.Overlay);
            spriteBatch.End();
        }

        _gumUIManager.Draw();
    }

    private readonly record struct RenderView(
        RoomManager Room, BossManager Bosses, Player FirstPlayer, Player SecondPlayer,
        Player LocalPlayer, ProjectileManager Projectiles, HudOverlay Overlay);

    private RenderView GetRenderView()
    {
        if (_raceWorld is { } race)
            return new(race.Room, race.Bosses, race.Player, null, race.Player, race.Projectiles, HudOverlay.None);

        if (_coopWorld is { } coop)
        {
            Player local = _coopSession.Role == CoopRole.Guest ? coop.Guest : coop.Host;
            return new(coop.Room, coop.Bosses, coop.Host, coop.Guest, local, null,
                local.IsDead ? HudOverlay.Death : HudOverlay.None);
        }

        var overlay = _gumUIManager.CurrentScene == UIScene.Victory ? HudOverlay.Victory :
            _player1.IsDead ? HudOverlay.Death : HudOverlay.None;
        return new(_roomManager, _bossManager, _player1, _secondPlayer, _player1, _projectileManager, overlay);
    }

    private void DrawBackground(SpriteBatch spriteBatch)
    {
        Texture2D background = _backgroundTextures[_worldHandler.BackgroundID];
        Rectangle tiledArea = new Rectangle(-background.Width, -(int)(background.Height / 2f), 5000, 5000);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearWrap);
        // A source rectangle larger than the texture triggers tiling.
        spriteBatch.Draw(background, tiledArea, tiledArea, Color.White);
        spriteBatch.End();
    }

    public void Dispose()
    {
        _coopSession.Dispose();
        if (_roomManager != null && _combatManager != null)
        {
            _roomManager.RoomLoaded -= _combatManager.Clear;
        }
        _statusEffectPixel?.Dispose();
    }
}
