using terraria.Networking;
using System;
using Microsoft.Xna.Framework;
using Gum.Wireframe;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;

using static terraria.Constants;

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

    internal static FrameworkElement BuildCoopMenu(CoopSession session, Action onBack, out Label status)
    {
        var panel = CreateCenteredColumnPanel();

        var title = new Label { Text =  AppName};
        panel.AddChild(title);

        AddButton("Host Online", session.HostOnline);
        AddButton("Host LAN", session.Host);

        panel.AddChild(new Label { Text = "Lobby code or host address" });
        var destination = new TextBox { Width = 220, Height = 34 };
        panel.AddChild(destination);

        AddButton("Join Online", () => session.JoinOnline(destination.Text));
        AddButton("Join LAN", () => session.JoinLan(destination.Text));
        AddButton("Join by Address", () => session.Join(destination.Text));
        AddButton("Back", onBack);

        status = new Label { Text = string.Empty };
        panel.AddChild(status);

        SetButtonColors(panel, Color.DimGray);

        return panel;

        void AddButton(string text, Action onClick)
        {
            var button = new Button { Text = text, Width = 220, Height = 40 };
            button.Click += (_, _) => onClick();
            panel.AddChild(button);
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

        var quitBtn = new Button { Text = "Quit", Width = 220, Height = 40 };
        quitBtn.Click += (_, _) => onQuit();
        panel.AddChild(quitBtn);

        SetButtonColors(panel, Color.Transparent);

        return panel;
    }

    internal static FrameworkElement BuildEscapeMenu(
        Action onResume,
        Action onOpenOptions,
        Action onReturnToMainMenu)
    {
        var panel = CreateCenteredColumnPanel();

        var title = new Label { Text = "PAUSED" };
        panel.AddChild(title);

        var resumeBtn = new Button { Text = "Resume", Width = 220, Height = 40 };
        resumeBtn.Click += (_, _) => onResume();
        panel.AddChild(resumeBtn);

        var optionsBtn = new Button { Text = "Options", Width = 220, Height = 40 };
        optionsBtn.Click += (_, _) => onOpenOptions();
        panel.AddChild(optionsBtn);

        var mainMenuBtn = new Button { Text = "Quit to Main Menu", Width = 220, Height = 40 };
        mainMenuBtn.Click += (_, _) => onReturnToMainMenu();;
        panel.AddChild(mainMenuBtn);

        SetButtonColors(panel, Color.DimGray);

        return panel;
    }
}
