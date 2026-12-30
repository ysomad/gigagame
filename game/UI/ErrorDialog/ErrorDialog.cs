using Godot;

namespace Game.UI;

/// <summary>
/// A popup over everything with the errors <see cref="ErrorLog"/> caught, each as it came, so a failure shows on
/// screen rather than as a black or frozen view. Copy puts them on the clipboard; Close hides them until the next.
/// </summary>
public partial class ErrorDialog : CanvasLayer
{
    private const string ScenePath = "res://UI/ErrorDialog/ErrorDialog.tscn";

    /// <summary>Characters kept on screen; the oldest go first.</summary>
    private const int MaxShownLength = 20000;

    private ErrorLog _log = null!;
    private Control _root = null!;
    private TextEdit _text = null!;
    private Input.MouseModeEnum _mouseBefore;

    public static ErrorDialog Create(ErrorLog log)
    {
        var dialog = GD.Load<PackedScene>(ScenePath).Instantiate<ErrorDialog>();
        dialog._log = log;
        return dialog;
    }

    public override void _Ready()
    {
        _root = GetNode<Control>("%Root");
        _text = GetNode<TextEdit>("%Text");
        GetNode<Button>("%Copy").Pressed += () => DisplayServer.ClipboardSet(_text.Text);
        GetNode<Button>("%Close").Pressed += Close;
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
