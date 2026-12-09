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

using SharpCompress.Common;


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

    private FrameworkElement _startMenuRoot;
    private FrameworkElement _coopMenuRoot;
    private Label _coopStatus;
    private VersusLobby _versusLobby;
    private Label _raceHud;
    private FrameworkElement _escapeMenuRoot;
    private Label _escapeMenuTitle;
    private FrameworkElement _optionsMenuRoot;
    private FrameworkElement _secretSettingsRoot;

    private KeyAction? _actionWaitingForRebind = null;
    private Button _buttonWaitingForRebind = null;
    private readonly Dictionary<KeyAction, Button> _keybindButtons = new();

    private readonly MultiplayerSession _multiplayerSession;

    public bool IsGamePaused => CurrentScene != UIScene.Playing;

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
            onQuit: () => _onExitGame?.Invoke());
        _coopMenuRoot = GumUIBuilder.BuildCoopMenu(_multiplayerSession,
            onBack: () =>
            {
                _multiplayerSession.Stop();
                ChangeScene(UIScene.StartMenu);
            },
            status: out _coopStatus);
        _escapeMenuRoot = GumUIBuilder.BuildEscapeMenu(
            onResume: () => ChangeScene(UIScene.Playing),
            onOpenOptions: () => ChangeScene(UIScene.OptionsMenu),
            onReturnToMainMenu: () =>
            {
                _multiplayerSession.Stop();
                ChangeScene(UIScene.StartMenu);
                GameStarted = false;
            }, out _escapeMenuTitle);
        _optionsMenuRoot = BuildOptionsMenu();
        _versusLobby = new VersusLobby(_multiplayerSession, () => ChangeScene(UIScene.StartMenu));
        _raceHud = new Label();
        _raceHud.AddToRoot();
        _raceHud.Visual.Anchor(Anchor.Top);
        _raceHud.Visual.Y = 12;
        _secretSettingsRoot = BuildSecretSettingsMenu();

        ChangeScene(UIScene.StartMenu);
    }

    public void ChangeScene(UIScene newScene)
    {
        // cancel any active keybind listening if switching menus
        CancelPendingRebind();

        if (CurrentScene != UIScene.OptionsMenu)
        {
            _previousScene = CurrentScene;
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
    }

    internal void SetRaceHud(string text)
    {
        _raceHud.IsVisible = !string.IsNullOrEmpty(text) &&
            CurrentScene is UIScene.Playing or UIScene.EscapeMenu or UIScene.OptionsMenu;
        if (_raceHud.IsVisible)
            _raceHud.Text = text;
        var panel = CreateCenteredColumnPanel();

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

        
        var difficultyBtn = new Button { Text = $"Difficulty: {GetDifficultyText()}", Width = 220, Height = 40 };
        difficultyBtn.Click += (_, _) =>
        {
            ChangeDifficulty();
            difficultyBtn.Text = $"Difficulty: {GetDifficultyText()}";
        };
        panel.AddChild(difficultyBtn);

        var quitBtn = new Button { Text = "Quit", Width = 220, Height = 40 };
        quitBtn.Click += (_, _) => _onExitGame?.Invoke();
        panel.AddChild(quitBtn);

        SetButtonColors(panel, Color.Transparent);

        return panel;
    }

    public void ChangeDifficulty()
    {
        Difficulty = (Difficulty + 1) % 3;
    }

    private string GetDifficultyText()
    {
        switch (Difficulty)
        {
            case 0:
            return "Easy";
            case 1:
            return "Medium";
            case 2:
            return "Hard";
            default:
            return "Unknown";
        }
    }

    private FrameworkElement BuildSecretSettingsMenu()
    {
        StackPanel panel = CreateCenteredColumnPanel();

        var title = new Label { Text = "SUPER SECRET SETTINGS" };
        panel.AddChild(title);

        var scrollViewer = new ScrollViewer
        {
            Width = 380,
            Height = 320
        };
        scrollViewer.InnerPanel.StackSpacing = 8;
        panel.AddChild(scrollViewer);

        var sliders = new List<Action>();

        void AddConstantSlider(string name, float min, float max, Func<float> getter, Action<float> setter)
        {
            var label = new Label { Text = $"{name}: {getter():0.00}" };
            var slider = new Slider
            {
                Width = 350,
                Minimum = min,
                Maximum = max,
                Value = getter(),
                IsMoveToPointEnabled = true
            };

            slider.ValueChanged += (_, _) =>
            {
                float val = (float)slider.Value;
                setter(val);
                label.Text = $"{name}: {val:0.00}";
            };

            sliders.Add(() =>
            {
                slider.Value = getter();
                label.Text = $"{name}: {getter():0.00}";
            });

            scrollViewer.AddChild(label);
            scrollViewer.AddChild(slider);
        }

        AddConstantSlider("Gravity", 0.05f, 3.0f, () => Gravity, v => Gravity = v);
        AddConstantSlider("Camera Follow Speed", 0.01f, 1.0f, () => FollowSpeed, v => FollowSpeed = v);
        AddConstantSlider("Void Floor", 0, 10000, () => VoidHeight, v => VoidHeight = v);

        var resetBtn = new Button { Text = "Reset Defaults", Width = 380, Height = 40 };
        resetBtn.Click += (_, _) =>
        {
            ResetSecretSettings();
            foreach (var refresh in sliders) refresh();
        };
        panel.AddChild(resetBtn);

        var backBtn = new Button { Text = "Back", Width = 380, Height = 40 };
        backBtn.Click += (_, _) => ChangeScene(_previousScene);
        panel.AddChild(backBtn);

        SetButtonColors(panel, Color.DimGray);

        return panel;
    }

    private FrameworkElement BuildEscapeMenu()
    {
        var panel = CreateCenteredColumnPanel();

        var title = new Label { Text = "PAUSED" };
        panel.AddChild(title);

        var resumeBtn = new Button { Text = "Resume", Width = 220, Height = 40 };
        resumeBtn.Click += (_, _) => ChangeScene(UIScene.Playing);
        panel.AddChild(resumeBtn);

        var optionsBtn = new Button { Text = "Options", Width = 220, Height = 40 };
        optionsBtn.Click += (_, _) => ChangeScene(UIScene.OptionsMenu);
        panel.AddChild(optionsBtn);

        var secretBtn = new Button { Text = "Super Secret Settings", Width = 220, Height = 40 };
        secretBtn.Click += (_, _) => ChangeScene(UIScene.SecretSettings);
        panel.AddChild(secretBtn);

        var mainMenuBtn = new Button { Text = "Quit to Main Menu", Width = 220, Height = 40 };
        mainMenuBtn.Click += (_, _) => {ChangeScene(UIScene.StartMenu); GameStarted = false;};
        panel.AddChild(mainMenuBtn);

        SetButtonColors(panel, Color.DimGray);


        return panel;
    }

    private FrameworkElement BuildOptionsMenu()
    {
        StackPanel panel = GumUIBuilder.CreateCenteredColumnPanel();

        var title = new Label { Text = "KEYBINDINGS (Click to Rebind)" };
        panel.AddChild(title);


        var scrollViewer = new ScrollViewer();

        scrollViewer.Width = 360;
        scrollViewer.Height = 300;
        panel.AddChild(scrollViewer);

        scrollViewer.InnerPanel.StackSpacing = 2;//spacing in between buttons

        
        foreach (KeyAction action in Enum.GetValues<KeyAction>())
        {
            if (action == KeyAction.Menu) continue; // keep Escape reserved for menu navigation

            var bindBtn = new Button
            {
                Text = $"{action}: {_playerInput.GetBindText(action)}",
                Width = 360,
                Height = 34
            };

            bindBtn.Click += (_, _) => StartListeningForRebind(action, bindBtn);

            _keybindButtons[action] = bindBtn;
            scrollViewer.AddChild(bindBtn);
        }

        var lable = new Label();
        panel.AddChild(lable);
        lable.Text = "Volume";

        var volumeSlider = new Slider();

        panel.AddChild(volumeSlider);
        //TODO: WILL ADD TO CONSTANTS LATERRRR
        volumeSlider.Width = 360;

        volumeSlider.Minimum = 0;
        volumeSlider.Maximum = 100;
        volumeSlider.Value = VolumeSetting;//start at 50
        volumeSlider.IsMoveToPointEnabled = true;

        //DEBUG:
        volumeSlider.ValueChanged += (_, _) =>
        {
            VolumeSetting = volumeSlider.Value;
            System.Diagnostics.Debug.WriteLine($"SliderVal: {volumeSlider.Value}");
        };

        var backBtn = new Button { Text = "Back", Width = 360, Height = 40 };
        backBtn.Click += (_, _) => ChangeScene(_previousScene);
        panel.AddChild(backBtn);

        GumUIBuilder.SetButtonColors(panel,Color.DimGray);

        return panel;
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
            else if (CurrentScene == UIScene.OptionsMenu)
                ChangeScene(_previousScene);
#if DEBUG
            else if (CurrentScene == UIScene.HitboxEditor)
                ChangeScene(UIScene.StartMenu);
#endif
        }

        GumService.Default.Update(gameTime);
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
