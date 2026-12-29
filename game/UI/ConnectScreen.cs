using Game.Net.Players;
using Game.Net.Transport;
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
    private readonly GameSettings _settings;
    private readonly Action _connect;
    private readonly Label _message = Ui.Label(string.Empty, 16);
    private readonly ProgressBar _progress = new()
    {
        MaxValue = 1.0,
        Step = 0.0,
        ShowPercentage = false,
        Visible = false,
    };
    private LineEdit _address = null!;
    private LineEdit _port = null!;
    private LineEdit _name = null!;
    private OptionButton _body = null!;

    /// <summary><paramref name="connect"/> runs with the settings already updated and saved.</summary>
    public ConnectScreen(GameSettings settings, Action connect)
    {
        _settings = settings;
        _connect = connect;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = Ui.CenteredPanel(this);
        box.AddChild(Ui.Label(Texts.Title, 32));
        _address = Ui.Field(box, Texts.Address, _settings.Address);
        _port = Ui.Field(box, Texts.Port, _settings.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        _name = Ui.Field(box, Texts.Name, _settings.Name);
        _body = Ui.Choice(box, Texts.Body, Texts.Bodies, (int)_settings.Body);
        _message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _message.AddThemeColorOverride("font_color", Ui.Danger);
        box.AddChild(_message);
        _progress.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Ui.Accent });
        box.AddChild(_progress);
        Ui.Button(box, Texts.Connect).Pressed += OnConnectPressed;
        Ui.Button(box, Texts.Quit).Pressed += () => GetTree().Quit();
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
        _settings.Name = Game.Net.Players.PlayerName.Sanitize(_name.Text);
        _name.Text = _settings.Name;
        _settings.Body = (BodyId)_body.Selected;
        _settings.Save();
        _connect();
    }
}
