using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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
#if DEBUG
    HitboxEditor
#endif
}

public class GumUIManager
{
    private readonly Game _game;
    private readonly PlayerInput _playerInput;
    private readonly Action _onExitGame;

    public UIScene CurrentScene { get; private set; } = UIScene.StartMenu;
    public bool GameStarted {get;set;} = false;
    public double VolumeSetting {get;set;} = 50;
    private UIScene _previousScene = UIScene.StartMenu;

    private FrameworkElement _startMenuRoot;
    private FrameworkElement _coopMenuRoot;
    private FrameworkElement _escapeMenuRoot;
    private FrameworkElement _optionsMenuRoot;

    private KeyAction? _actionWaitingForRebind = null;
    private Button _buttonWaitingForRebind = null;
    private readonly Dictionary<KeyAction, Button> _keybindButtons = new();

    private readonly CoopHost _coopHost = new();
    private readonly CoopClient _coopClient = new();
    private CancellationTokenSource _coopCancellation;
    private Task _coopTask;
    private Task _coopConnected;
    private string _coopOperation;

    public bool IsGamePaused => CurrentScene != UIScene.Playing;

    public GumUIManager(Game game, PlayerInput playerInput, Action onExitGame)
    {
        _game = game;
        _playerInput = playerInput;
        _onExitGame = onExitGame;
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
            onOpenOptions: () => ChangeScene(UIScene.OptionsMenu),
#if DEBUG
            onOpenEditor: () => ChangeScene(UIScene.HitboxEditor),
#endif
            onQuit: () => _onExitGame?.Invoke());
        _coopMenuRoot = GumUIBuilder.BuildCoopMenu(
            onBack: () =>
            {
                _coopCancellation?.Cancel();
                ChangeScene(UIScene.StartMenu);
            },
            onHost: () => StartCoopAttempt(
                _coopHost.RunAsync, "Hosting", "Waiting for a guest on 127.0.0.1:5050..."),
            onJoin: () => StartCoopAttempt(
                _coopClient.RunAsync, "Joining", "Connecting to 127.0.0.1:5050..."));
        _escapeMenuRoot = GumUIBuilder.BuildEscapeMenu(
            onResume: () => ChangeScene(UIScene.Playing),
            onOpenOptions: () => ChangeScene(UIScene.OptionsMenu),
            onReturnToMainMenu: () =>
            {
                ChangeScene(UIScene.StartMenu);
                GameStarted = false;
            });
        _optionsMenuRoot = BuildOptionsMenu();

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
        _optionsMenuRoot.IsVisible = CurrentScene == UIScene.OptionsMenu;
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
        CheckCoopAttempt();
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
        GumService.Default.Draw();
    }

    private void StartCoopAttempt(
        Func<Action, CancellationToken, Task> runAsync, string operation, string waitingMessage)
    {
        if (_coopTask != null)
        {
            return;
        }

        _coopCancellation = new CancellationTokenSource();
        _coopOperation = operation;
        var connected = new TaskCompletionSource();
        _coopConnected = connected.Task;
        _coopTask = runAsync(() => connected.TrySetResult(), _coopCancellation.Token);
        if (!_coopTask.IsCompleted)
        {
            Console.WriteLine(waitingMessage);
        }
    }

    private void CheckCoopAttempt()
    {
        if (_coopConnected?.IsCompletedSuccessfully == true)
        {
            Console.WriteLine("Co-op connected.");
            _coopConnected = null;
        }

        if (_coopTask == null || !_coopTask.IsCompleted)
        {
            return;
        }

        if (_coopTask.IsFaulted)
        {
            Console.WriteLine($"{_coopOperation} failed: {_coopTask.Exception.GetBaseException().Message}");
        }

        _coopCancellation.Dispose();
        _coopCancellation = null;
        _coopTask = null;
        _coopConnected = null;
        _coopOperation = null;
    }
}
