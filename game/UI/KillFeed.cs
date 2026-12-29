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
    private const int FontSize = 14;
    private const int IconSize = 16;
    private const int NameOutline = 3;
    private const int Separation = 6;
    private const int BorderWidth = 1;
    private static readonly Color PillColor = new(0f, 0f, 0f, 0.55f);
    private static readonly Color OutlineColor = new(0f, 0f, 0f, 0.8f);
    private static readonly Color OwnColor = Colors.White;

    private const string HeadshotIcon =
        "<circle cx='8' cy='8' r='5.5' fill='none' stroke='#fff' stroke-width='1.5'/>" +
        "<path d='M8 0v4M8 12v4M0 8h4M12 8h4' stroke='#fff' stroke-width='1.5'/>" +
        "<circle cx='8' cy='8' r='1.5' fill='#fff'/>";

    /// <summary>A scope's lens struck through: the kill was made without looking through it.</summary>
    private const string NoScopeIcon =
        "<circle cx='8' cy='8' r='5.5' fill='none' stroke='#fff' stroke-width='1.5'/>" +
        "<path d='M8 4v8M4 8h8' stroke='#fff' stroke-width='1'/>" +
        "<path d='M2 14L14 2' stroke='#fff' stroke-width='2'/>";

    private const string SkullIcon =
        "<path fill-rule='evenodd' fill='#fff' d='M8 1a6.5 6.5 0 0 0-6.5 6.5c0 2.2 1.1 3.6 2.5 4.4V15h8v-3.1" +
        "c1.4-.8 2.5-2.2 2.5-4.4A6.5 6.5 0 0 0 8 1zM5.5 6.3a1.7 1.7 0 1 0 0 3.4a1.7 1.7 0 1 0 0-3.4z" +
        "M10.5 6.3a1.7 1.7 0 1 0 0 3.4a1.7 1.7 0 1 0 0-3.4z'/>";

    /// <summary>The strike's icon, drawn in 24 units, scaled down to <see cref="IconSize"/>.</summary>
    private const string StrikeShapes = "<g transform='scale(0.6667)'>" + StrikeRules.Icon + "</g>";

    private readonly Row[] _rows = new Row[Lines];
    private Texture2D? _headshot;
    private Texture2D? _noScope;
    private Texture2D? _skull;
    private Texture2D? _strike;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _headshot = Ui.Icon(HeadshotIcon, IconSize, IconSize);
        _noScope = Ui.Icon(NoScopeIcon, IconSize, IconSize);
        _skull = Ui.Icon(SkullIcon, IconSize, IconSize);
        _strike = Ui.Icon(StrikeShapes, IconSize, IconSize);

        for (var i = 0; i < _rows.Length; i++)
        {
            _rows[i] = new Row(this);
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
        row.Weapon.Texture = entry.IsSelfKill ? _skull : entry.IsStrike ? _strike : WeaponIcons.Of(entry.Weapon);
        row.NoScope.Visible = entry.IsNoScope;
        row.Headshot.Visible = entry.IsHeadshot;
        row.Victim.Text = victim;
        row.Victim.AddThemeColorOverride("font_color", entry.VictimId == entry.OwnId ? OwnColor : victimColor);
        row.Pill.SetBorderWidthAll(entry.IsOwn ? BorderWidth : 0);
    }

    private static StyleBoxFlat NewPill()
    {
        var pill = new StyleBoxFlat
        {
            BgColor = PillColor,
            BorderColor = OwnColor,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };
        pill.SetCornerRadiusAll(4);
        return pill;
    }

    private static Label NameLabel()
    {
        var label = Ui.Label(string.Empty, FontSize);
        label.AddThemeConstantOverride("outline_size", NameOutline);
        label.AddThemeColorOverride("font_outline_color", OutlineColor);
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }

    private static TextureRect IconRect() => new()
    {
        StretchMode = TextureRect.StretchModeEnum.KeepCentered,
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore,
    };

    private sealed class Row
    {
        public Row(KillFeed feed)
        {
            Panel.MouseFilter = MouseFilterEnum.Ignore;
            Panel.Visible = false;
            Panel.AddThemeStyleboxOverride("panel", Pill);
            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.AddThemeConstantOverride("separation", Separation);
            line.AddChild(Killer);
            line.AddChild(Weapon);
            line.AddChild(NoScope);
            line.AddChild(Headshot);
            line.AddChild(Victim);
            Headshot.Texture = feed._headshot;
            NoScope.Texture = feed._noScope;
            Panel.AddChild(line);
            feed.AddChild(Panel);
        }

        public PanelContainer Panel { get; } = new();

        /// <summary>The row's own style, so its border color can change without making a new one.</summary>
        public StyleBoxFlat Pill { get; } = NewPill();

        public Label Killer { get; } = NameLabel();

        public TextureRect Weapon { get; } = IconRect();

        public TextureRect NoScope { get; } = IconRect();

        public TextureRect Headshot { get; } = IconRect();

        public Label Victim { get; } = NameLabel();

        public float Left { get; set; }
    }
}
