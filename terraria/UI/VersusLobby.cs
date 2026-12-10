using System;
using Gum.Forms.Controls;
using Microsoft.Xna.Framework;
using terraria.Networking;

namespace terraria.UI;

internal sealed class VersusLobby
{
    private readonly MultiplayerSession _session;
    private readonly StackPanel _panel;
    private readonly TextBox _username;
    private readonly Label _status;
    private readonly Label _leaderboard;
    private string _validationError;

    public VersusLobby(MultiplayerSession session, Action onBack)
    {
        _session = session;
        _panel = GumUIBuilder.CreateCenteredColumnPanel();
        var title = new Label { Text = "LAN VS Boss Rush" };
        _panel.AddChild(title);
        _panel.AddChild(new Label { Text = "Username" });
        _username = new TextBox { Width = 220, Height = 34 };
        _panel.AddChild(_username);

        bool online = false;
        var host = AddButton("Host LAN Race", () => Connect(online ? _session.HostOnlineRace : _session.HostRace));
        var codeLabel = new Label { Text = "Six-character LAN lobby code" };
        _panel.AddChild(codeLabel);
        var lobbyCode = new TextBox { Width = 220, Height = 34 };
        _panel.AddChild(lobbyCode);
        var join = AddButton("Join LAN Race", () => Connect(name =>
        {
            if (online)
                _session.JoinOnlineRace(name, lobbyCode.Text);
            else
                _session.JoinRace(name, lobbyCode.Text);
        }));
        var switchMode = AddButton("Switch to Online", null);
        switchMode.Click += (_, _) =>
        {
            _session.Stop();
            _validationError = null;
            online = !online;
            string mode = online ? "Online" : "LAN";
            title.Text = $"{mode} VS Boss Rush";
            host.Text = $"Host {mode} Race";
            join.Text = $"Join {mode} Race";
            codeLabel.Text = $"Six-character {mode} lobby code";
            switchMode.Text = online ? "Switch to LAN" : "Switch to Online";
            lobbyCode.Text = string.Empty;
        };
        _status = new Label { Text = string.Empty };
        _panel.AddChild(_status);
        _panel.AddChild(new Label { Text = "Leaderboard" });
        _leaderboard = new Label { Text = string.Empty };
        _panel.AddChild(_leaderboard);
        AddButton("Back", () =>
        {
            _session.Stop();
            onBack();
        });
        GumUIBuilder.SetButtonColors(_panel, Color.DimGray);
    }

    public void SetVisible(bool visible)
    {
        _panel.IsVisible = visible;
        if (visible)
        {
            _validationError = null;
            _leaderboard.Text = RaceLeaderboard.Display();
            RefreshStatus();
        }
    }

    public void RefreshStatus()
    {
        string text = _validationError ?? _session.StatusText;
        if (_status.Text != text)
            _status.Text = text;
    }

    private void Connect(Action<string> start)
    {
        string name = _username.Text?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 20 || Array.Exists(name.ToCharArray(), char.IsControl))
        {
            _validationError = "Enter a username of 1 to 20 characters.";
            return;
        }

        _validationError = null;
        start(name);
    }

    private Button AddButton(string text, Action onClick)
    {
        var button = new Button { Text = text, Width = 220, Height = 40 };
        button.Click += (_, _) => onClick?.Invoke();
        _panel.AddChild(button);
        return button;
    }
}
