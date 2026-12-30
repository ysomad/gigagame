using Game.Combat;
using Game.Combat.Weapons;

using System;

using Godot;

namespace Game.UI;

/// <summary>
/// Recent kills, newest on top, right-aligned under its anchor: each a dark pill with the killer, the weapon's
/// silhouette, no-scope and headshot marks and the victim. Others' names are drawn in their model colors; the own name
/// and the border of a row the own player is in are white, a color no other player has. A new row slides in, every row
/// fades out before it goes. Rows are made once and reused; a frame only moves and fades them.
/// </summary>
public partial class KillFeed : Control
{
    private const int Lines = 4;
    private const float LifeSeconds = 5f;
    private const float FadeSeconds = 0.5f;
    private const float SlideSeconds = 0.15f;
    private const float SlideDistance = 40f;
    private const float RowGap = 4f;
    private const int IconSize = 16;
    private const int BorderWidth = 1;
    private static readonly Color OwnColor = Colors.White;

    /// <summary>The strike's icon, drawn in 24 units, scaled down to <see cref="IconSize"/>.</summary>
    private const string StrikeShapes = "<g transform='scale(0.6667)'>" + StrikeRules.Icon + "</g>";

    private readonly Row[] _rows = new Row[Lines];
    private Texture2D? _strike;

    /// <summary>One kill's pill (<c>KillFeedRow.tscn</c>), made <see cref="Lines"/> times.</summary>
    [Export]
    public PackedScene RowScene { get; set; } = null!;

    /// <summary>A self kill's mark in place of the weapon.</summary>
    [Export]
    public Texture2D Skull { get; set; } = null!;

    public override void _Ready()
    {
        _strike = Ui.Icon(StrikeShapes, IconSize, IconSize);
        for (var i = 0; i < _rows.Length; i++)
        {
            var panel = RowScene.Instantiate<PanelContainer>();
            AddChild(panel);
            _rows[i] = new Row(panel);
        }
    }

    public override void _Process(double delta)
    {
        var top = 0f;
        for (var i = 0; i < _rows.Length; i++)
        {
            var row = _rows[i];
            row.Left -= (float)delta;
            row.Panel.Visible = row.Left > 0f;
            if (!row.Panel.Visible)
            {
                continue;
            }

            var age = LifeSeconds - row.Left;
            var slideIn = Mathf.Clamp(age / SlideSeconds, 0f, 1f);
            var fadeOut = Mathf.Clamp(row.Left / FadeSeconds, 0f, 1f);
            var slide = SlideDistance * (1f - slideIn) * (1f - slideIn);
            var size = row.Panel.GetCombinedMinimumSize();
            row.Panel.Size = size;
            row.Panel.Position = new Vector2(-size.X + slide, top);
            row.Panel.Modulate = new Color(1f, 1f, 1f, slideIn * fadeOut);
            top += size.Y + RowGap;
        }
    }

    /// <summary>The oldest row is reused for the new kill and moved to the top.</summary>
    /// <param name="killerColor">The killer's body color, as <paramref name="victimColor"/> is the victim's.</param>
    public void Add(in KillFeedEntry entry, string killer, Color killerColor, string victim, Color victimColor)
    {
        var row = _rows[^1];
        for (var i = _rows.Length - 1; i > 0; i--)
        {
            _rows[i] = _rows[i - 1];
        }

        _rows[0] = row;
        row.Left = LifeSeconds;
        row.Killer.Visible = !entry.IsSelfKill;
        row.Killer.Text = killer;
        row.Killer.AddThemeColorOverride("font_color", entry.KillerId == entry.OwnId ? OwnColor : killerColor);
        row.Weapon.Texture = entry.IsSelfKill ? Skull : entry.IsStrike ? _strike : WeaponIcons.Of(entry.Weapon);
        row.NoScope.Visible = entry.IsNoScope;
        row.Headshot.Visible = entry.IsHeadshot;
        row.Victim.Text = victim;
        row.Victim.AddThemeColorOverride("font_color", entry.VictimId == entry.OwnId ? OwnColor : victimColor);
        row.Pill.SetBorderWidthAll(entry.IsOwn ? BorderWidth : 0);
    }

    /// <summary>One <c>KillFeedRow.tscn</c>: the pill, its parts, and how long it still shows.</summary>
    private sealed class Row
    {
        public Row(PanelContainer panel)
        {
            Panel = panel;
            Pill = (StyleBoxFlat)panel.GetThemeStylebox("panel");
            Killer = panel.GetNode<Label>("Line/Killer");
            Weapon = panel.GetNode<TextureRect>("Line/Weapon");
            NoScope = panel.GetNode<TextureRect>("Line/NoScope");
            Headshot = panel.GetNode<TextureRect>("Line/Headshot");
            Victim = panel.GetNode<Label>("Line/Victim");
        }

        public PanelContainer Panel { get; }

        /// <summary>The row's own style (local to its scene): its border changes without making a new one.</summary>
        public StyleBoxFlat Pill { get; }

        public Label Killer { get; }

        public TextureRect Weapon { get; }

        public TextureRect NoScope { get; }

        public TextureRect Headshot { get; }

        public Label Victim { get; }

        public float Left { get; set; }
    }
}
