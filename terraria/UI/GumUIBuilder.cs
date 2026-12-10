using terraria.Networking;
using System;
using Microsoft.Xna.Framework;
using Gum.Wireframe;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;

using static terraria.Constants;
using System.Collections.Generic;
using terraria.Players;
using terraria.Combat;

namespace terraria.UI;

internal static class GumUIBuilder
{
    internal static void SetButtonColors(Panel panel, Color c)
    {
        foreach (var child in panel.Visual.Children)
        {
            if (child is ButtonVisual buttonVisual)
            {
                buttonVisual.BackgroundColor = c;
                
                if (buttonVisual.FormsControlAsObject is Button button)
                {
                    button.UpdateState();
                }
            }
        }
    }

    internal static void RegisterStyledButtons(
    GraphicalUiElement container,
    Color backgroundColor,
    Action<Button, ButtonVisual> onRegisterButton)
    {
        foreach (var child in container.Children)
        {
            if (child is ButtonVisual buttonVisual && buttonVisual.FormsControlAsObject is Button button)
            {
                buttonVisual.BackgroundColor = backgroundColor;
                buttonVisual.Anchor(Anchor.Top);

                if (buttonVisual.TextInstance != null)
                {
                    buttonVisual.TextInstance.Anchor(Anchor.Center);
                    buttonVisual.TextInstance.HorizontalAlignment = RenderingLibrary.Graphics.HorizontalAlignment.Center;
                    buttonVisual.TextInstance.VerticalAlignment = RenderingLibrary.Graphics.VerticalAlignment.Center;
                }

                onRegisterButton?.Invoke(button, buttonVisual);
                button.UpdateState();
            }
        }
    }

    internal static StackPanel CreateCenteredColumnPanel()
    {
        StackPanel panel = new StackPanel
        {
            Spacing = 12
        };
        panel.AddToRoot();
        panel.Visual.Anchor(Anchor.Center);
        return panel;
    }

    internal static FrameworkElement BuildCoopMenu(MultiplayerSession session, Action onBack, out Label status,Action <Button, ButtonVisual> registerButton)
    {
        var panel = CreateCenteredColumnPanel();

        var title = new Label { Text = "LAN Co-op" };
        panel.AddChild(title);

        bool online = false;
        var host = AddButton("Host LAN", () =>
        {
            if (online)
                session.HostOnline();
            else
                session.HostLan();
        });

        var codeLabel = new Label { Text = "Six-character LAN lobby code" };
        panel.AddChild(codeLabel);
        var destination = new TextBox { Width = 220, Height = 34 };
        panel.AddChild(destination);

        var join = AddButton("Join LAN", () =>
        {
            if (online)
                session.JoinOnline(destination.Text);
            else
                session.JoinLan(destination.Text);
        });
        var switchMode = AddButton("Switch to Online", null);
        switchMode.Click += (_, _) =>
        {
            session.Stop();
            online = !online;
            string mode = online ? "Online" : "LAN";
            title.Text = $"{mode} Co-op";
            host.Text = $"Host {mode}";
            join.Text = $"Join {mode}";
            codeLabel.Text = $"Six-character {mode} lobby code";
            switchMode.Text = online ? "Switch to LAN" : "Switch to Online";
            destination.Text = string.Empty;
        };
        AddButton("Back", onBack);

        status = new Label { Text = string.Empty };
        panel.AddChild(status);

        RegisterStyledButtons(panel.Visual, Color.Transparent, registerButton);

        return panel;

        Button AddButton(string text, Action onClick)
        {
            var button = new Button { Text = text, Width = 220, Height = 40 };
            button.Click += (_, _) => onClick?.Invoke();
            panel.AddChild(button);
            return button;
        }
    }

    internal static FrameworkElement BuildStartMenu(
        Action onStart,
        Action onOpenCoop,
        Action onOpenVersus,
        Action onOpenOptions,
#if DEBUG
        Action onOpenEditor,
#endif
    Action<Button, ButtonVisual> registerButton,
        Action onQuit)
    {
        var panel = CreateCenteredColumnPanel();

        var title = new Label { Text =  AppName};
        panel.AddChild(title);

        var startBtn = new Button { Text = "Start", Width = 220, Height = 40 };
        startBtn.Click += (_, _) => onStart();;
        panel.AddChild(startBtn);

        var coopBtn = new Button { Text = "Co-Op", Width = 220, Height = 40 };
        coopBtn.Click += (_, _) => onOpenCoop();
        panel.AddChild(coopBtn);

        var versusBtn = new Button { Text = "VS Mode", Width = 220, Height = 40 };
        versusBtn.Click += (_, _) => onOpenVersus();
        panel.AddChild(versusBtn);

        var optionsBtn = new Button { Text = "Options", Width = 220, Height = 40 };
        optionsBtn.Click += (_, _) => onOpenOptions();
        panel.AddChild(optionsBtn);

#if DEBUG
        var editorBtn = new Button { Text = "Enemy Hitbox Editor", Width = 220, Height = 40 };
        editorBtn.Click += (_, _) => onOpenEditor();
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
        quitBtn.Click += (_, _) => onQuit();
        panel.AddChild(quitBtn);

        RegisterStyledButtons(panel.Visual, Color.Transparent, registerButton);

        

        return panel;
    }

    internal static FrameworkElement BuildEscapeMenu(
        Action onResume,
        Action onOpenOptions,
        Action onReturnToMainMenu,
        Action onSecretSettings,
        Action<Button, ButtonVisual> registerButton,
        out Label title)
    {
        var panel = CreateCenteredColumnPanel();

        title = new Label { Text = "PAUSED" };
        panel.AddChild(title);

        var resumeBtn = new Button { Text = "Resume", Width = 220, Height = 40 };
        resumeBtn.Click += (_, _) => onResume();
        panel.AddChild(resumeBtn);

        var optionsBtn = new Button { Text = "Options", Width = 220, Height = 40 };
        optionsBtn.Click += (_, _) => onOpenOptions();
        panel.AddChild(optionsBtn);

        var secretBtn = new Button { Text = "Super Secret Settings", Width = 220, Height = 40 };
        secretBtn.Click += (_, _) => onSecretSettings();
        panel.AddChild(secretBtn);

        var mainMenuBtn = new Button { Text = "Quit to Main Menu", Width = 220, Height = 40 };
        mainMenuBtn.Click += (_, _) => onReturnToMainMenu();;
        panel.AddChild(mainMenuBtn);

        RegisterStyledButtons(panel.Visual, Color.Transparent, registerButton);

        return panel;
    }

    internal static FrameworkElement BuildOptionsMenu(
        PlayerInput playerInput,
        double initialVolume,
        Action<double> onVolumeChanged,
        Action<KeyAction, Button> onStartRebind,
        Action onBack,
        Dictionary<KeyAction, Button> keybindButtons,
        Action<Button, ButtonVisual> registerButton)
    {
        StackPanel panel = CreateCenteredColumnPanel();

        var title = new Label { Text = "KEYBINDINGS (Click to Rebind)" };
        panel.AddChild(title);

        var scrollViewer = new ScrollViewer
        {
            Width = 360,
            Height = 300
        };
        panel.AddChild(scrollViewer);
        scrollViewer.InnerPanel.StackSpacing = 2;

        foreach (KeyAction action in Enum.GetValues<KeyAction>())
        {
            if (action == KeyAction.Menu) continue;

            var bindBtn = new Button
            {
                Text = $"{action}: {playerInput.GetBindText(action)}",
                Width = 360,
                Height = 34,
            };
            RegisterStyledButtons(bindBtn.Visual, Color.Transparent, registerButton);

            bindBtn.Click += (_, _) => onStartRebind(action, bindBtn);

            keybindButtons[action] = bindBtn;
            scrollViewer.AddChild(bindBtn);
        }

        RegisterStyledButtons(scrollViewer.InnerPanel, Color.Transparent, registerButton);

        var volumeLabel = new Label { Text = "Volume" };
        panel.AddChild(volumeLabel);

        var volumeSlider = new Slider
        {
            Width = 360,
            Minimum = 0,
            Maximum = 100,
            Value = initialVolume,
            IsMoveToPointEnabled = true
        };
        volumeSlider.ValueChanged += (_, _) => onVolumeChanged(volumeSlider.Value);
        panel.AddChild(volumeSlider);

        var backBtn = new Button { Text = "Back", Width = 360, Height = 40 };
        backBtn.Click += (_, _) => onBack();
        panel.AddChild(backBtn);

        RegisterStyledButtons(panel.Visual, Color.Transparent, registerButton);

        return panel;
    }

    internal static FrameworkElement BuildSecretSettingsMenu(
        Action onBack, 
        Action onOpenWeaponStats, 
        Action<Button, ButtonVisual> registerButton)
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
        AddConstantSlider("Camera Follow Speed", 0.7f, 0.85f, () => FollowSpeed, v => FollowSpeed = v);
        AddConstantSlider("Void Floor", 0f, 10000f, () => VoidHeight, v => VoidHeight = v);

        var resetBtn = new Button { Text = "Reset Defaults", Width = 380, Height = 40 };
        resetBtn.Click += (_, _) =>
        {
            ResetSecretSettings();
            foreach (var refresh in sliders) refresh();
        };
        panel.AddChild(resetBtn);

        var weaponStatsBtn = new Button { Text = "Weapon & Combat Stats", Width = 380, Height = 40 };
        weaponStatsBtn.Click += (_, _) => onOpenWeaponStats();
        panel.AddChild(weaponStatsBtn);

         var difficultyBtn = new Button { Text = $"Difficulty: {GetDifficultyText()}", Width = 220, Height = 40 };
        difficultyBtn.Click += (_, _) =>
        {
            ChangeDifficulty();
            difficultyBtn.Text = $"Difficulty: {GetDifficultyText()}";
        };
        panel.AddChild(difficultyBtn);

        var backBtn = new Button { Text = "Back", Width = 380, Height = 40 };
        backBtn.Click += (_, _) => onBack();
        panel.AddChild(backBtn);

        RegisterStyledButtons(panel.Visual, Color.Transparent, registerButton);

        return panel;
    }

    internal static FrameworkElement BuildWeaponStatsMenu(
    Action onBack,
    Action<Button, ButtonVisual> registerButton)
    {
        StackPanel panel = CreateCenteredColumnPanel();

        var title = new Label { Text = "WEAPON & COMBAT STATS" };
        panel.AddChild(title);

        var scrollViewer = new ScrollViewer
        {
            Width = 380,
            Height = 320
        };
        scrollViewer.InnerPanel.StackSpacing = 8;
        panel.AddChild(scrollViewer);

        var refreshActions = new List<Action>();

        void AddIntSlider(string name, int min, int max, Func<int> getter, Action<int> setter)
        {
            var label = new Label { Text = $"{name}: {getter()}" };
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
                int val = (int)Math.Round(slider.Value);
                setter(val);
                label.Text = $"{name}: {val}";
            };

            refreshActions.Add(() =>
            {
                slider.Value = getter();
                label.Text = $"{name}: {getter()}";
            });

            scrollViewer.AddChild(label);
            scrollViewer.AddChild(slider);
        }

        AddIntSlider("Wooden Sword Damage", 1, 500,
            () => TerrariaStats.BaseWoodenSwordDamage,
            v => { TerrariaStats.BaseWoodenSwordDamage = v; TerrariaStats.ApplyDifficulty(); });
        AddIntSlider("Magic Dagger Damage", 1, 2000,
            () => TerrariaStats.BaseMagicDaggerDamage,
            v => { TerrariaStats.BaseMagicDaggerDamage = v; TerrariaStats.ApplyDifficulty(); });
        AddIntSlider("Wooden Bow Damage", 1, 500,
            () => TerrariaStats.BaseWoodenBowDamage,
            v => {TerrariaStats.BaseWoodenBowDamage = v; TerrariaStats.ApplyDifficulty(); });

        AddIntSlider("Fire Bow Damage", 1, 500,
            () => TerrariaStats.BaseFireBowDamage,
            v => {TerrariaStats.BaseFireBowDamage = v; TerrariaStats.ApplyDifficulty(); });

        AddIntSlider("Amethyst Staff Damage", 1, 500,
            () => TerrariaStats.BaseAmethystStaffDamage,
            v => {TerrariaStats.BaseAmethystStaffDamage = v; TerrariaStats.ApplyDifficulty(); });


        AddIntSlider("Frost Staff Damage", 1, 500,
            () => TerrariaStats.BaseFrostStaffDamage,
            v => {TerrariaStats.BaseFrostStaffDamage = v; TerrariaStats.ApplyDifficulty(); });


        AddIntSlider("Wooden Yoyo Damage", 1, 500,
            () => TerrariaStats.BaseWoodenYoyoDamage,
            v => {TerrariaStats.BaseWoodenYoyoDamage = v; TerrariaStats.ApplyDifficulty(); });


        AddIntSlider("Leather Whip Damage", 1, 500,
            () => TerrariaStats.BaseLeatherWhipDamage,
            v => {TerrariaStats.BaseLeatherWhipDamage = v; TerrariaStats.ApplyDifficulty(); });


        // player / boss 
        AddIntSlider("Player Max Health", 10, 2000, () => TerrariaStats.BasePlayerHealth, v => {TerrariaStats.BasePlayerHealth = v; TerrariaStats.ApplyDifficulty();});
        AddIntSlider("Player Max Mana", 10, 2000, () => TerrariaStats.BasePlayerMana, v => {TerrariaStats.BasePlayerMana = v; TerrariaStats.ApplyDifficulty();});
        AddIntSlider("Blue Slime Health", 1, 5000, () => TerrariaStats.BaseBlueSlimeHealth, v => {TerrariaStats.BaseBlueSlimeHealth = v; TerrariaStats.ApplyDifficulty();});
        AddIntSlider("Eye of Cthulhu Health", 100, 20000, () => TerrariaStats.BaseEyeHealth, v => {TerrariaStats.BaseEyeHealth = v; TerrariaStats.ApplyDifficulty();});
        AddIntSlider("Queen Bee Health", 100, 20000, () => TerrariaStats.BaseQueenBeeHealth, v => {TerrariaStats.BaseQueenBeeHealth = v; TerrariaStats.ApplyDifficulty();});

        var resetBtn = new Button { Text = "Reset Defaults", Width = 380, Height = 40 };
        resetBtn.Click += (_, _) =>
        {
            TerrariaStats.ResetDefaults();
            foreach (var refresh in refreshActions)
            {
                refresh();
            }
        };
        panel.AddChild(resetBtn);

        var backBtn = new Button { Text = "Back", Width = 380, Height = 40 };
        backBtn.Click += (_, _) => onBack();
        panel.AddChild(backBtn);

        RegisterStyledButtons(panel.Visual, Color.DimGray, registerButton);

        return panel;
    }

    private static void ChangeDifficulty()
    {
        Difficulty = (Difficulty + 1) % 3;
        TerrariaStats.ApplyDifficulty();
    }

    private static string GetDifficultyText() => Difficulty switch
    {
        0 => "Easy",
        1 => "Medium",
        2 => "Hard",
        _ => "Unknown"
    };
}
