using Game.Combat;
using Game.Combat.Scores;
using Game.Simulation;

using System;

using Godot;

namespace Game.UI;

/// <summary>
/// Everyone's kills, assists, deaths, kill ratio and ping, most kills first, shown while Tab is held. Texts change only
/// when the server sends a new scoreboard or the board opens, never per frame.
/// </summary>
public partial class Scoreboard : Control
{
    private const int FontSize = 16;
    private static readonly Color Background = new(0f, 0f, 0f, 0.8f);
    private static readonly Color Header = new(0.55f, 0.55f, 0.55f);
    private static readonly Color Text = new(0.8f, 0.8f, 0.8f);
    private static readonly Color Own = new(1f, 1f, 1f);

    private static readonly string[] Columns =
    {
        Texts.PlayerColumn, Texts.KillsColumn, Texts.AssistsColumn, Texts.DeathsColumn,
        Texts.KillDeathColumn, Texts.PingColumn,
    };

    private readonly Func<int, string> _nameOf;
    private readonly Func<int, Color> _colorOf;
    private readonly Label[,] _cells = new Label[MatchLimits.MaxPlayers, Columns.Length];
    private readonly ScoreRow[] _sorted = new ScoreRow[MatchLimits.MaxPlayers];
    private int _shownVersion = -1;

    /// <param name="nameOf">A player's name by entity id.</param>
    /// <param name="colorOf">A player's body color by entity id; names are drawn in it, the own one white.</param>
    public Scoreboard(Func<int, string> nameOf, Func<int, Color> colorOf)
    {
        _nameOf = nameOf;
        _colorOf = colorOf;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        var box = Ui.CenteredPanel(this, Ui.WidePanelWidth, Background);
        IgnoreMouse(this);
        var grid = new GridContainer { Columns = Columns.Length, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 24);
        box.AddChild(grid);
        for (var column = 0; column < Columns.Length; column++)
        {
            grid.AddChild(Cell(Columns[column], column, Header));
        }

        for (var row = 0; row < MatchLimits.MaxPlayers; row++)
        {
            for (var column = 0; column < Columns.Length; column++)
            {
                _cells[row, column] = Cell(string.Empty, column, Text);
                grid.AddChild(_cells[row, column]);
            }
        }
    }

    /// <summary>Shows or hides the board; redraws only when it opens or the scores changed while open.</summary>
    public void Refresh(bool open, ReadOnlySpan<ScoreRow> scores, int version, int ownEntityId)
    {
        if (open != Visible)
        {
            Visible = open;
            _shownVersion = -1;
        }

        if (!open || version == _shownVersion)
        {
            return;
        }

        _shownVersion = version;
        var count = Sort(scores);
        for (var row = 0; row < MatchLimits.MaxPlayers; row++)
        {
            ShowRow(row, row < count ? _sorted[row] : null, ownEntityId);
        }
    }

    /// <summary>Insertion sort into a reused array: ten rows at most.</summary>
    private int Sort(ReadOnlySpan<ScoreRow> scores)
    {
        var count = Math.Min(scores.Length, _sorted.Length);
        for (var i = 0; i < count; i++)
        {
            var row = scores[i];
            var at = i;
            while (at > 0 && ScoreRatios.Compare(row, _sorted[at - 1]) < 0)
            {
                _sorted[at] = _sorted[at - 1];
                at--;
            }

            _sorted[at] = row;
        }

        return count;
    }

    private void ShowRow(int row, ScoreRow? score, int ownEntityId)
    {
        for (var column = 0; column < Columns.Length; column++)
        {
            _cells[row, column].Visible = score.HasValue;
        }

        if (score is not ScoreRow shown)
        {
            return;
        }

        var isOwn = shown.EntityId == ownEntityId;
        var color = isOwn ? Own : Text;
        SetCell(row, 0, _nameOf(shown.EntityId), isOwn ? Own : _colorOf(shown.EntityId));
        SetCell(row, 1, Texts.Count(shown.Kills), color);
        SetCell(row, 2, Texts.Count(shown.Assists), color);
        SetCell(row, 3, Texts.Count(shown.Deaths), color);
        SetCell(row, 4, Texts.Ratio(ScoreRatios.KillDeath(shown.Kills, shown.Deaths)), color);
        SetCell(row, 5, Texts.Ping(shown.PingMilliseconds), color);
    }

    private void SetCell(int row, int column, string text, Color color)
    {
        var cell = _cells[row, column];
        cell.Text = text;
        cell.AddThemeColorOverride("font_color", color);
    }

    /// <summary>The name column fills the width and reads left to right; numbers line up on the right.</summary>
    private static Label Cell(string text, int column, Color color)
    {
        var label = Ui.Label(text, FontSize);
        label.MouseFilter = MouseFilterEnum.Ignore;
        label.AddThemeColorOverride("font_color", color);
        if (column == 0)
        {
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        else
        {
            label.HorizontalAlignment = HorizontalAlignment.Right;
        }

        return label;
    }

    /// <summary>The board never takes clicks from the game underneath.</summary>
    private static void IgnoreMouse(Control control)
    {
        control.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var child in control.GetChildren())
        {
            if (child is Control childControl)
            {
                IgnoreMouse(childControl);
            }
        }
    }
}
