using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Gum;
using Gum.Wireframe;
using MonoGameLibrary.Input;
using terraria.Players;
using terraria.Networking;
using Gum.Forms.Controls;
using static terraria.Constants;

using SharpCompress.Common;
using Gum.Forms.DefaultVisuals.V3;


namespace terraria.UI;

public enum UIScene
{
    StartMenu,
    CoopMenu,
    Playing,    
    EscapeMenu,  
    OptionsMenu,
    Victory,
    VersusLobby,
    SecretSettings,
    WeaponStatsSettings,
#if DEBUG
    HitboxEditor
#endif
}

public class GumUIManager
{
    private readonly Game _game;
    private readonly PlayerInput _playerInput;
    private readonly Action _onExitGame;
    private readonly Action _onLeaveVictory;

    public UIScene CurrentScene { get; private set; } = UIScene.StartMenu;
    public bool GameStarted {get;set;} = false;
    public double VolumeSetting {get;set;} = 50;
    private UIScene _previousScene = UIScene.StartMenu;
    private readonly Stack<UIScene> _sceneHistory = new();

    private FrameworkElement _startMenuRoot;
    private FrameworkElement _coopMenuRoot;
    private Label _coopStatus;
    private VersusLobby _versusLobby;
    private Label _raceHud;
    private FrameworkElement _escapeMenuRoot;
    private Label _escapeMenuTitle;
    private FrameworkElement _optionsMenuRoot;
    private FrameworkElement _secretSettingsRoot;
    private FrameworkElement _weaponStatsRoot;

    private KeyAction? _actionWaitingForRebind = null;
    private Button _buttonWaitingForRebind = null;
    private readonly Dictionary<KeyAction, Button> _keybindButtons = new();

    private readonly MultiplayerSession _multiplayerSession;

    public bool IsGamePaused => CurrentScene != UIScene.Playing;

    private sealed class TerrariaButtonEffect
    {
        public Button Button;
        public ButtonVisual Visual;
        public float BaseWidth;
        public float BaseHeight;
        public float CurrentScale = 1.0f;
        public float TargetScale = 1.0f;
        public bool IsHovered;
        public float ClickFlashTimer;
    }

    private readonly List<TerrariaButtonEffect> _styledButtons = new();

    internal GumUIManager(Game game, PlayerInput playerInput, Action onExitGame, MultiplayerSession multiplayerSession,
        Action onLeaveVictory)
    {
        _game = game;
        _playerInput = playerInput;
        _onExitGame = onExitGame;
        _multiplayerSession = multiplayerSession;
        _onLeaveVictory = onLeaveVictory;
    }

    public void Initialize()
    {
        GumService.Default.Initialize(_game);

        _startMenuRoot = GumUIBuilder.BuildStartMenu(
            onStart: () =>
            {
                ChangeScene(UIScene.Playing);
                GameStarted = true;
            },
            onOpenCoop: () => ChangeScene(UIScene.CoopMenu),
            onOpenVersus: () => ChangeScene(UIScene.VersusLobby),
            onOpenOptions: () => ChangeScene(UIScene.OptionsMenu),
#if DEBUG
            onOpenEditor: () => ChangeScene(UIScene.HitboxEditor),
#endif
            registerButton: RegisterButtonEffect,
            onQuit: () => _onExitGame?.Invoke());
        _coopMenuRoot = GumUIBuilder.BuildCoopMenu(_multiplayerSession,
            onBack: () =>
            {
                _multiplayerSession.Stop();
                ChangeScene(UIScene.StartMenu);
            },
            registerButton: RegisterButtonEffect,
            status: out _coopStatus);
        _escapeMenuRoot = GumUIBuilder.BuildEscapeMenu(
            onResume: () => ChangeScene(UIScene.Playing),
            onOpenOptions: () => ChangeScene(UIScene.OptionsMenu),
            onReturnToMainMenu: () =>
            {
                _multiplayerSession.Stop();
                ChangeScene(UIScene.StartMenu);
                GameStarted = false;
            },
           onSecretSettings: () => ChangeScene(UIScene.SecretSettings),
            registerButton: RegisterButtonEffect,
            out _escapeMenuTitle);

        

        _optionsMenuRoot = GumUIBuilder.BuildOptionsMenu(
            _playerInput,
            VolumeSetting,
            onVolumeChanged: val => VolumeSetting = val,
            onStartRebind: StartListeningForRebind,
            onBack: () => GoBack(),
            keybindButtons: _keybindButtons,
            registerButton: RegisterButtonEffect);

        _secretSettingsRoot = GumUIBuilder.BuildSecretSettingsMenu(
            onBack: () => GoBack(),
            onOpenWeaponStats: () => ChangeScene(UIScene.WeaponStatsSettings),
            registerButton: RegisterButtonEffect);

        _weaponStatsRoot = GumUIBuilder.BuildWeaponStatsMenu(
            onBack: () => GoBack(),
            registerButton: RegisterButtonEffect);


        _versusLobby = new VersusLobby(_multiplayerSession, () => ChangeScene(UIScene.StartMenu));
        _raceHud = new Label();
        _raceHud.AddToRoot();
        _raceHud.Visual.Anchor(Anchor.Top);
        _raceHud.Visual.Y = 12;

        ChangeScene(UIScene.StartMenu);
    }

    private void RegisterButtonEffect(Button button, ButtonVisual buttonVisual)
    {
        var effect = new TerrariaButtonEffect
        {
            Button = button,
            Visual = buttonVisual,
            BaseWidth = button.Width,
            BaseHeight = button.Height
        };

        button.Click += (_, _) =>
        {
            effect.ClickFlashTimer = 0.15f;
            effect.CurrentScale = 1.22f;
        };

        _styledButtons.Add(effect);
    }

    public void ChangeScene(UIScene newScene, bool pushHistory = true)
    {
        // cancel any active keybind listening if switching menus
        CancelPendingRebind();

        if (pushHistory && CurrentScene != newScene && CurrentScene != UIScene.Playing)
        {
            _sceneHistory.Push(CurrentScene);
        }

        if (CurrentScene != UIScene.OptionsMenu)
        {
            _previousScene = CurrentScene;
        }

        if (newScene is UIScene.Playing or UIScene.StartMenu)
        {
            _sceneHistory.Clear();
        }

        CurrentScene = newScene;

        _startMenuRoot.IsVisible = CurrentScene == UIScene.StartMenu;
        _coopMenuRoot.IsVisible = CurrentScene == UIScene.CoopMenu;
        _escapeMenuRoot.IsVisible = CurrentScene == UIScene.EscapeMenu;
        
        if (_escapeMenuRoot.IsVisible)
            _escapeMenuTitle.Text = _multiplayerSession.Role.HasValue && _multiplayerSession.Coop != null
                ? "CO-OP IN PROGRESS" : "PAUSED";
        _optionsMenuRoot.IsVisible = CurrentScene == UIScene.OptionsMenu;
        _versusLobby.SetVisible(CurrentScene == UIScene.VersusLobby);
        _raceHud.IsVisible = false;
        _secretSettingsRoot.IsVisible = CurrentScene == UIScene.SecretSettings;
        _weaponStatsRoot.IsVisible = CurrentScene == UIScene.WeaponStatsSettings;
    }

    public void GoBack()
    {
        UIScene target = _sceneHistory.Count > 0 ? _sceneHistory.Pop() : UIScene.StartMenu;
        ChangeScene(target, pushHistory: false);
    }

    internal void SetRaceHud(string text)
    {
        _raceHud.IsVisible = !string.IsNullOrEmpty(text) &&
            CurrentScene is UIScene.Playing or UIScene.EscapeMenu or UIScene.OptionsMenu;
        if (_raceHud.IsVisible)
            _raceHud.Text = text;
        var panel = GumUIBuilder.CreateCenteredColumnPanel();

        var title = new Label { Text =  AppName};
        panel.AddChild(title);

        var startBtn = new Button { Text = "Start", Width = 220, Height = 40 };
        startBtn.Click += (_, _) => {ChangeScene(UIScene.Playing); GameStarted = true;};
        panel.AddChild(startBtn);

        var optionsBtn = new Button { Text = "Options", Width = 220, Height = 40 };
        optionsBtn.Click += (_, _) => ChangeScene(UIScene.OptionsMenu);
        panel.AddChild(optionsBtn);

#if DEBUG
        var editorBtn = new Button { Text = "Enemy Hitbox Editor", Width = 220, Height = 40 };
        editorBtn.Click += (_, _) => ChangeScene(UIScene.HitboxEditor);
        panel.AddChild(editorBtn);
#endif
    }


    private void StartListeningForRebind(KeyAction action, Button button)
    {
        CancelPendingRebind();
        _actionWaitingForRebind = action;
        _buttonWaitingForRebind = button;
        _buttonWaitingForRebind.Text = $"{action}: [Press Any Key/Button...]";
    }

    private void CancelPendingRebind()
    {
        if (_actionWaitingForRebind.HasValue && _buttonWaitingForRebind != null)
        {
            var act = _actionWaitingForRebind.Value;
            _buttonWaitingForRebind.Text = $"{act}: {_playerInput.GetBindText(act)}";
        }
        _actionWaitingForRebind = null;
        _buttonWaitingForRebind = null;
    }

    public void Update(GameTime gameTime, InputManager inputManager)
    {
        System.ArgumentNullException.ThrowIfNull(inputManager);
        System.ArgumentNullException.ThrowIfNull(gameTime);
        if (CurrentScene == UIScene.Victory && inputManager.Keyboard.WasKeyJustPressed(Keys.Enter))
        {
            _onLeaveVictory();
            GameStarted = false;
            ChangeScene(UIScene.StartMenu);
            return;
        }

        if (CurrentScene == UIScene.OptionsMenu && _actionWaitingForRebind.HasValue)
        {
            if (TryCaptureNewBinding(inputManager))
            {
                GumService.Default.Update(gameTime);
                return;
            }
        }

        if (_playerInput.IsNewPress(KeyAction.Menu))
        {
            if (CurrentScene == UIScene.Playing)
                ChangeScene(UIScene.EscapeMenu);
            else if (CurrentScene == UIScene.EscapeMenu)
                ChangeScene(UIScene.Playing);
            else if (CurrentScene is UIScene.OptionsMenu or UIScene.SecretSettings or UIScene.WeaponStatsSettings)
                GoBack();
        #if DEBUG
            else if (CurrentScene == UIScene.HitboxEditor)
                ChangeScene(UIScene.StartMenu);
        #endif
        }

        GumService.Default.Update(gameTime);
        UpdateButtonEffects(gameTime);
    }


    private void UpdateButtonEffects(GameTime gameTime)
    {
        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        float lerpSpeed = MathHelper.Clamp(dt * 18f, 0f, 1f);
        var cursor = GumService.Default.Cursor;

        for (int i = 0; i < _styledButtons.Count; i++)
        {
            TerrariaButtonEffect item = _styledButtons[i];

            if (!item.Button.IsVisible)
            {
                item.IsHovered = false;
                item.TargetScale = 1.0f;
                item.CurrentScale = 1.0f;
                item.ClickFlashTimer = 0f;
                if (item.Visual.TextInstance != null)
                {
                    item.Visual.TextInstance.FontScale = 1.0f;
                    item.Visual.TextInstance.Color = Color.White;
                }
                continue;
            }

            item.IsHovered = item.Visual.HasCursorOver(cursor);
            item.TargetScale = item.IsHovered ? 1.15f : 1.0f;
            item.CurrentScale = MathHelper.Lerp(item.CurrentScale, item.TargetScale, lerpSpeed);

            Color targetColor;
            if (item.ClickFlashTimer > 0f)
            {
                item.ClickFlashTimer -= dt;
                targetColor = Color.OrangeRed;
            }
            else if (item.IsHovered)
            {
                targetColor = Color.Gold;
            }
            else
            {
                targetColor = Color.White;
            }

            if (item.Visual.TextInstance != null)
            {
                item.Visual.TextInstance.FontScale = item.CurrentScale;
                item.Visual.TextInstance.Color = targetColor;
            }
        }
    }

    private bool TryCaptureNewBinding(InputManager inputManager)
    {
        //cancel rebind when esc
        if (inputManager.Keyboard.WasKeyJustPressed(Keys.Escape))
        {
            CancelPendingRebind();
            return true;
        }

        Keys[] pressedKeys = inputManager.Keyboard.CurrentState.GetPressedKeys();
        foreach (Keys key in pressedKeys)
        {
            if (inputManager.Keyboard.WasKeyJustPressed(key))
            {
                ApplyRebind(new TriggerKey(key));
                return true;
            }
        }

        foreach (MouseButton mb in Enum.GetValues<MouseButton>())
        {
            if (inputManager.Mouse.WasButtonJustPressed(mb))
            {
                ApplyRebind(new TriggerKey(mb));
                return true;
            }
        }

        var pad = inputManager.GamePads[(int)PlayerIndex.One];
        foreach (Buttons btn in Enum.GetValues<Buttons>())
        {
            if (pad.IsButtonDown(btn))
            {
                ApplyRebind(new TriggerKey(btn));
                return true;
            }
        }

        return false;
    }

    private void ApplyRebind(TriggerKey newTrigger)
    {
        KeyAction action = _actionWaitingForRebind.Value;
        _playerInput.RebindPrimary(action, newTrigger);
        _buttonWaitingForRebind.Text = $"{action}: {_playerInput.GetBindText(action)}";

        _actionWaitingForRebind = null;
        _buttonWaitingForRebind = null;
    }


    public void Draw()
    {
        if (CurrentScene == UIScene.CoopMenu && _coopStatus.Text != _multiplayerSession.StatusText)
        {
            _coopStatus.Text = _multiplayerSession.StatusText;
        }

        if (CurrentScene == UIScene.VersusLobby)
            _versusLobby.RefreshStatus();

        GumService.Default.Draw();
    }
}
