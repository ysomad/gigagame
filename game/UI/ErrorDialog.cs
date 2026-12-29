using Godot;

namespace Game.UI;

/// <summary>
/// A popup over everything with the errors <see cref="ErrorLog"/> caught, each as it came, so a failure shows on
/// screen rather than as a black or frozen view. Copy puts them on the clipboard; Close hides them until the next.
/// </summary>
public partial class ErrorDialog : CanvasLayer
{
    /// <summary>Above every other layer of the game.</summary>
    private const int TopLayer = 128;

    private const int DialogWidth = 720;
    private const int TextHeight = 280;

    /// <summary>Characters kept on screen; the oldest go first.</summary>
    private const int MaxShownLength = 20000;

    private readonly ErrorLog _log;
    private readonly Control _root = new();
    private readonly TextEdit _text = new() { Editable = false, WrapMode = TextEdit.LineWrappingMode.Boundary };
    private Input.MouseModeEnum _mouseBefore;

    public ErrorDialog(ErrorLog log)
    {
        _log = log;
        Layer = TopLayer;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.Visible = false;
        AddChild(_root);
        var box = Ui.CenteredPanel(_root, DialogWidth);
        var title = Ui.Label(Texts.ErrorTitle, 24);
        title.AddThemeColorOverride("font_color", Ui.Danger);
        box.AddChild(title);
        _text.CustomMinimumSize = new Vector2(0, TextHeight);
        box.AddChild(_text);
        var buttons = Ui.ButtonRow(box);
        Ui.Button(buttons, Texts.Copy).Pressed += () => DisplayServer.ClipboardSet(_text.Text);
        Ui.Button(buttons, Texts.Close).Pressed += Close;
    }

    public override void _Process(double delta)
    {
        var added = false;
        while (_log.TryTake(out var error))
        {
            _text.Text = _text.Text.Length == 0 ? error : _text.Text + "\n" + error;
            added = true;
        }

        if (!added)
        {
            return;
        }

        if (_text.Text.Length > MaxShownLength)
        {
            _text.Text = _text.Text[^MaxShownLength..];
        }

        _text.ScrollVertical = _text.GetLineCount();
        if (!_root.Visible)
        {
            _mouseBefore = Input.MouseMode;
            _root.Visible = true;
        }

        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    private void Close()
    {
        _root.Visible = false;
        _text.Text = string.Empty;
        Input.MouseMode = _mouseBefore;
    }
}
