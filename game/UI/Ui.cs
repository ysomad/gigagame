using Godot;

namespace Game.UI;

/// <summary>Small builders for code-made UI, so every screen looks alike.</summary>
public static class Ui
{
    private const int Spacing = 8;
    private const int PanelWidth = 420;
    public const int WidePanelWidth = 560;
    public static readonly Color Accent = new(0.1f, 1f, 0.9f);
    public static readonly Color Danger = new(1f, 0.25f, 0.35f);
    private static readonly Color Panel = new(0.06f, 0.04f, 0.1f, 0.92f);

    /// <summary>A centered panel holding a vertical list; add rows to the returned box.</summary>
    public static VBoxContainer CenteredPanel(Control parent, int width = PanelWidth)
    {
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = Panel,
            ContentMarginLeft = 24,
            ContentMarginRight = 24,
            ContentMarginTop = 24,
            ContentMarginBottom = 24,
        });
        center.AddChild(panel);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", Spacing);
        panel.AddChild(box);
        return box;
    }

    public static Label Label(string text, int size = 18)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    public static LineEdit Field(Container parent, string caption, string value)
    {
        parent.AddChild(Label(caption, 14));
        var field = new LineEdit { Text = value };
        parent.AddChild(field);
        return field;
    }

    /// <summary>A two-column grid of settings rows: captions on the left, controls on the right.</summary>
    public static GridContainer Rows()
    {
        var rows = new GridContainer { Columns = 2 };
        rows.AddThemeConstantOverride("h_separation", Spacing * 2);
        rows.AddThemeConstantOverride("v_separation", Spacing);
        return rows;
    }

    public static HSlider Slider(Container parent, string caption, double min, double max, double step, double value)
    {
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value };
        AddRow(parent, caption, slider);
        return slider;
    }

    /// <summary>A dropdown of <paramref name="items"/> with <paramref name="selected"/> chosen.</summary>
    public static OptionButton Choice(Container parent, string caption, string[] items, int selected)
    {
        var choice = new OptionButton();
        foreach (var item in items)
        {
            choice.AddItem(item);
        }

        choice.Select(selected);
        AddRow(parent, caption, choice);
        return choice;
    }

    public static CheckBox Check(Container parent, string caption, bool on)
    {
        var check = new CheckBox { ButtonPressed = on };
        AddRow(parent, caption, check);
        return check;
    }

    /// <summary>A row of buttons sharing the width equally; add buttons with <see cref="Button"/>.</summary>
    public static HBoxContainer ButtonRow(Container parent)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", Spacing);
        parent.AddChild(row);
        return row;
    }

    public static Button Button(Container parent, string text)
    {
        var button = new Button { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        parent.AddChild(button);
        return button;
    }

    /// <summary>A caption and its control, one row of <see cref="Rows"/>.</summary>
    private static void AddRow(Container parent, string caption, Control control)
    {
        parent.AddChild(Label(caption, 14));
        control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        parent.AddChild(control);
    }
}
