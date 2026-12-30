using Game.Net.Transport;
using Game.Players;
using Game.Settings;
using Game.Simulation;

using System;

using Godot;

namespace Game.UI;

/// <summary>
/// Address, port, name and character, remembered in the settings, how the connection is going until the match shows,
/// and why the last connection ended, its error as it came. The character is picked here only: it is kept for the
/// whole match.
/// </summary>
public partial class ConnectScreen : Control
{
    private const string ScenePath = "res://UI/ConnectScreen/ConnectScreen.tscn";

    private GameSettings _settings = null!;
    private Action _connect = null!;
    private Label _message = null!;
    private ProgressBar _progress = null!;
    private LineEdit _address = null!;
    private LineEdit _port = null!;
    private LineEdit _name = null!;
    private OptionButton _body = null!;

    /// <summary><paramref name="connect"/> runs with the settings already updated and saved.</summary>
    public static ConnectScreen Create(GameSettings settings, Action connect)
    {
        var screen = GD.Load<PackedScene>(ScenePath).Instantiate<ConnectScreen>();
        screen._settings = settings;
        screen._connect = connect;
        return screen;
    }

    public override void _Ready()
    {
        _message = GetNode<Label>("%Message");
        _progress = GetNode<ProgressBar>("%Progress");
        _address = GetNode<LineEdit>("%Address");
        _port = GetNode<LineEdit>("%Port");
        _name = GetNode<LineEdit>("%Name");
        _body = GetNode<OptionButton>("%Body");
        _address.Text = _settings.Address;
        _port.Text = _settings.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _name.Text = _settings.Name;
        foreach (var body in Texts.Bodies)
        {
            _body.AddItem(body);
        }

        _body.Select((int)_settings.Body);
        GetNode<Button>("%Connect").Pressed += OnConnectPressed;
        GetNode<Button>("%Quit").Pressed += () => GetTree().Quit();
        _address.TextSubmitted += _ => OnConnectPressed();
        _name.TextSubmitted += _ => OnConnectPressed();
    }

    /// <summary>
    /// Shows the screen with how the connection is going, until the match shows; <paramref name="progress"/> from 0
    /// to 1 fills the bar, null hides it.
    /// </summary>
    public void ShowStatus(string status, double? progress = null)
    {
        _progress.Visible = progress.HasValue;
        _progress.Value = progress ?? 0.0;
        _message.Text = status;
        _message.AddThemeColorOverride("font_color", Colors.White);
        Visible = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    /// <summary>Moves the bar only, the status kept.</summary>
    public void ShowProgress(double progress) => _progress.Value = progress;

    /// <summary>Shows the screen again with why the last connection ended.</summary>
    public void ShowMessage(string message)
    {
        _progress.Visible = false;
        _message.Text = message;
        _message.AddThemeColorOverride("font_color", Ui.Danger);
        Visible = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    private void OnConnectPressed()
    {
        if (!int.TryParse(_port.Text.Trim(), out var port) || !Game.Net.Transport.NetworkPort.IsValid(port))
        {
            ShowMessage(Texts.BadPort);
            return;
        }

        _settings.Address = _address.Text.Trim();
        _settings.Port = port;
        _settings.Name = PlayerName.Sanitize(_name.Text);
        _name.Text = _settings.Name;
        _settings.Body = (BodyId)_body.Selected;
        _settings.Save();
        _connect();
    }
}
