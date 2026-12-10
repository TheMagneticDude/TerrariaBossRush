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
using terraria.Inventory;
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
    private readonly MultiplayerSession _multiplayerSession = new();
    private CoopMatch _coopWorld;
    private RaceWorld _raceWorld;

    private sealed record RaceWorld(
        RoomManager Room, BossManager Bosses, Player Player, ProjectileManager Projectiles,
        CombatManager Combat, Vector2 PreviousCameraPosition, RaceMatch Match, MultiplayerRole Role)
    {
        public RaceSnapshot Opponent { get; set; }
        public bool OpponentDisconnected { get; set; }
        public bool RemoteRecorded { get; set; }
        public bool SaveFailed { get; set; }
        public TimeSpan NextHudRefresh { get; set; }
        public string HudText { get; set; }
    }
    private ContentManager _content;

#if DEBUG
    private PlayerInput _scriptedInput;
    private int _scriptedTick;
#endif

    private MusicPlayer _music;

    private WorldHandler _worldHandler;
    private Texture2D _menuBackground;
    private List<Texture2D> _backgroundTextures;

    private UIManager _uiManager;
    private GumUIManager _gumUIManager;
    private InventoryUI _inventoryUI;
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
        _player1 = PlayerFactory.Create(content, _p1Input);
#if DEBUG
        if (Array.Exists(Environment.GetCommandLineArgs(), argument => argument == "--test-coop-movement"))
        {
            _scriptedInput = new PlayerInput(_inputManager);
            _secondPlayer = PlayerFactory.Create(content, _scriptedInput);
        }
#endif
        BossFactory.Instance.TargetPlayer = _player1;
        BossFactory.Instance.Projectiles = _projectileManager;
        StartMusic(content);
        _uiManager = new UIManager(content);
        InitializeRooms();

        _gumUIManager = new GumUIManager(game, _p1Input, onExitGame, _multiplayerSession, ResetCompletedRush);
        _gumUIManager.Initialize();
        _inventoryUI = new InventoryUI(_player1.Hotbar.Inventory);
    }

    private void ResetCompletedRush()
    {
        if (_coopWorld != null)
        {
            _multiplayerSession.Stop();
            return;
        }

        _roomManager.ResetRoom();
        _player1.ResetVitals();
        _secondPlayer?.ResetVitals();
        _worldHandler.CameraPosition = _player1.Position;
    }

    private void LoadVisuals(ContentManager content, GraphicsDevice graphicsDevice)
    {
        _menuBackground = content.Load<Texture2D>("Background/Forestbackground");

        _backgroundTextures = [
            content.Load<Texture2D>("Background/mushroom"),
            content.Load<Texture2D>("Background/crimson"),
            content.Load<Texture2D>("Background/honeycomb")
        ];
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
        _roomManager = new RoomManager(new RoomFactory(), _bossManager, _player1, _secondPlayer, _worldHandler);
        _combatManager = new CombatManager(_projectileManager);
        _roomManager.RoomLoaded += _combatManager.Clear;
        _roomManager.RoomLoaded += ApplyRoomLoadouts;
        _roomManager.LoadCurrentRoom();
    }

    private void ApplyRoomLoadouts()
    {
        RoomLoadout.Apply(_player1, _roomManager.CurrentStage, _projectileManager);
        if (_secondPlayer != null)
        {
            RoomLoadout.Apply(_secondPlayer, _roomManager.CurrentStage, _projectileManager);
        }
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

        bool inventoryWasOpen = _inventoryUI.IsOpen;

        _gumUIManager.Update(gameTime, _inputManager);

        bool canOpenInventory = _gumUIManager.CurrentScene == UIScene.Playing && _coopWorld == null && _raceWorld == null && !_multiplayerSession.Role.HasValue && !_player1.IsDead;

        if (canOpenInventory)
        {
            if (_p1Input.IsNewPress(KeyAction.ToggleInventory))
            {
                _inventoryUI.Toggle();
            }
        }
        else if (_inventoryUI.IsOpen)
        {
            _inventoryUI.SetVisible(false);
        }

        _p1Input.BlockItemInput = inventoryWasOpen || _inventoryUI.IsOpen;

        var lastOpponent = _multiplayerSession.RemoteRace;
        UpdateCoopSession();
        UpdateRace(gameTime, lastOpponent);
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

        if (_coopWorld is { } coop)
        {
            coop.Update(gameTime, !_gumUIManager.IsGamePaused);
            _worldHandler.Update(coop.LocalPlayer.Position);
            if (coop.Complete && _gumUIManager.CurrentScene == UIScene.Playing)
                _gumUIManager.ChangeScene(UIScene.Victory);
            return;
        }

        if (_raceWorld == null && !_gumUIManager.IsGamePaused)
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

    private void UpdateRace(GameTime gameTime, RaceSnapshot lastOpponent)
    {
        var race = _raceWorld;
        RaceSnapshot remote;
        bool connected = _multiplayerSession.Role.HasValue && _multiplayerSession.LocalRace != null;
        if (connected)
        {
            if (_multiplayerSession.RemoteRace is not { } currentOpponent)
                return;

            remote = currentOpponent;
            race ??= BeginRace(_multiplayerSession.Role.Value, _multiplayerSession.LocalRace);
        }
        else
        {
            if (race == null)
                return;

            remote = lastOpponent ?? race.Opponent;
            if (_gumUIManager.CurrentScene == UIScene.StartMenu ||
                (!race.Match.Local.IsTerminal && !remote.IsTerminal))
            {
                LeaveRace();
                return;
            }
        }

        bool opponentChanged = remote != race.Opponent || race.OpponentDisconnected != !connected;
        race.Opponent = remote;
        race.OpponentDisconnected = !connected;

        var local = race.Match.Local;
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
            _multiplayerSession.PublishRace(race.Match.Local);
            if (race.Role == MultiplayerRole.Host && race.Match.Local.State == RaceState.Finished)
                RecordRaceResult(race, race.Match.Local);
        }

        if (race.Role == MultiplayerRole.Host && !race.RemoteRecorded && remote.State == RaceState.Finished)
        {
            race.RemoteRecorded = true;
            RecordRaceResult(race, remote);
        }

        if (race.HudText == null || opponentChanged || race.Match.Local != local ||
            gameTime.TotalGameTime >= race.NextHudRefresh)
        {
            race.HudText = RaceStatus(race, remote);
            race.NextHudRefresh = gameTime.TotalGameTime + TimeSpan.FromMilliseconds(100);
        }
        _gumUIManager.SetRaceHud(race.HudText);
    }

    private RaceWorld BeginRace(MultiplayerRole role, RaceSnapshot local)
    {
        var projectiles = new ProjectileManager();
        var player = PlayerFactory.Create(_content, _p1Input);
        var bosses = new BossManager();
        var room = new RoomManager(new RoomFactory(player, projectiles), bosses, player, _worldHandler);
        var combat = new CombatManager(projectiles);
        room.RoomLoaded += combat.Clear;
        room.RoomLoaded += () => RoomLoadout.Apply(player, room.CurrentStage, projectiles);

        room.LoadCurrentRoom();

        var match = new RaceMatch(role, local, _multiplayerSession.RaceClockOffset);
        _raceWorld = new RaceWorld(room, bosses, player, projectiles, combat, _worldHandler.CameraPosition, match, role);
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
            return string.Empty;

        long ticks = elapsed.Ticks;
        bool opponentForfeited = race.OpponentDisconnected && !remote.IsTerminal;
        string opponentStatus = opponentForfeited ? "Disconnected (DNF)" : DescribeRaceResult(remote);
        string status = $"{RaceLeaderboard.FormatTime(ticks)}   |   Boss room {local.Stage}/{race.Room.StageCount}" +
            $"\n{local.Username}: {DescribeRaceResult(local)}   |   {remote.Username}: {opponentStatus}";

        RaceResult outcome = local.ResultAgainst(remote, race.OpponentDisconnected);
        string result = outcome switch
        {
            RaceResult.LocalWin => $"{local.Username} wins",
            RaceResult.RemoteWin => $"{remote.Username} wins",
            RaceResult.Tie => "Tie",
            _ => null
        };

        if (result != null)
            status += $"\n{result}   |   Esc for menu";
        else if (local.IsTerminal && outcome == RaceResult.Pending)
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
        _multiplayerSession.Update();

        if (_coopWorld != null && _multiplayerSession.Role == null)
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

        if (_coopWorld != null || _multiplayerSession.Role is not { } role ||
            _gumUIManager.CurrentScene != UIScene.CoopMenu)
        {
            return;
        }

        _coopWorld = new CoopMatch(role, _multiplayerSession.Coop, _content, _inputManager, _p1Input,
            _worldHandler.CameraPosition, _worldHandler);
        _worldHandler.CameraPosition = _coopWorld.LocalPlayer.Position;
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

            
            view.FirstPlayer.Draw(spriteBatch);
            view.SecondPlayer?.Draw(spriteBatch);
            if (_coopWorld is { } coop)
                coop.DrawProjectiles(spriteBatch);
            else
                view.Projectiles?.Draw(spriteBatch);
            view.Room.Draw(spriteBatch);

            //draw bosses last
            view.Bosses.DrawAll(spriteBatch, _statusEffectVisuals);

            spriteBatch.End();

            spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            _uiManager.Draw(spriteBatch, view.LocalPlayer, view.Bosses, view.Overlay, view.Countdown);
            spriteBatch.End();
        }

        _gumUIManager.Draw();
    }

    private readonly record struct RenderView(
        RoomManager Room, BossManager Bosses, Player FirstPlayer, Player SecondPlayer,
        Player LocalPlayer, ProjectileManager Projectiles, HudOverlay Overlay, int Countdown = 0);

    private RenderView GetRenderView()
    {
        if (_raceWorld is { } race)
        {
            var raceOverlay = HudOverlay.None;
            int countdown = 0;
            if (_gumUIManager.CurrentScene == UIScene.Playing)
            {
                if (race.Match.Local.State == RaceState.Countdown)
                    countdown = (int)Math.Clamp(Math.Ceiling(-race.Match.Elapsed.TotalSeconds), 1, 3);
                else
                    raceOverlay = race.Match.Local.ResultAgainst(race.Opponent, race.OpponentDisconnected) switch
                    {
                        RaceResult.LocalWin => HudOverlay.RaceVictory,
                        RaceResult.RemoteWin => HudOverlay.RaceLoss,
                        RaceResult.NoFinishers => HudOverlay.BothDnf,
                        _ => HudOverlay.None
                    };
            }

            return new(race.Room, race.Bosses, race.Player, null, race.Player, race.Projectiles, raceOverlay, countdown);
        }

        if (_coopWorld is { } coop)
        {
            return new(coop.Room, coop.Bosses, coop.Host, coop.Guest, coop.LocalPlayer, null,
                coop.Complete ? HudOverlay.Victory : coop.LocalPlayer.IsDead ? HudOverlay.Death : HudOverlay.None);
        }

        var overlay = _gumUIManager.CurrentScene == UIScene.Victory ? HudOverlay.Victory :
            _player1.IsDead ? HudOverlay.Death : HudOverlay.None;
        return new(_roomManager, _bossManager, _player1, _secondPlayer, _player1, _projectileManager, overlay);
    }

    private void DrawBackground(SpriteBatch spriteBatch)
    {
        Texture2D background;

        if (!_gumUIManager.GameStarted)
        {
            background = _menuBackground;
        }
        else
        {
            background = _backgroundTextures[GetRenderView().Room.BackgroundId];
        }
        
        Rectangle tiledArea = new Rectangle(-background.Width, -(int)(background.Height / 2f), 5000, 5000);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearWrap);
        // A source rectangle larger than the texture triggers tiling.
        spriteBatch.Draw(background, tiledArea, tiledArea, Color.White);
        spriteBatch.End();
    }

    public void Dispose()
    {
        if (_inventoryUI != null)
        {
            _inventoryUI.Dispose();
        }

        _multiplayerSession.Dispose();
        if (_roomManager != null && _combatManager != null)
        {
            _roomManager.RoomLoaded -= _combatManager.Clear;
            _roomManager.RoomLoaded -= ApplyRoomLoadouts;
        }
        _statusEffectPixel?.Dispose();
    }
}
