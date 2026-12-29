using Game.Combat.Weapons;
using Game.Combat.Weapons.Skills;
using Game.Simulation;

using System;

using Godot;

namespace Game.UI;

/// <summary>
/// The weapons carried, bottom right above the ammo: a row per slot (its key, the weapon's silhouette and name), the
/// one in hand bright, the holstered one dim, an empty slot hidden; and beside them the held weapon's skill, if it
/// has one, with its key and a shade that drains as its cooldown runs out. Changes only when a value does.
/// </summary>
public partial class WeaponPanel : VBoxContainer
{
    private const int NameSize = 16;
    private const int KeySize = 14;
    private const int SkillIconScale = 2;
    private const float HolsteredOpacity = 0.4f;
    private static readonly Color CooldownShade = new(0f, 0f, 0f, 0.65f);

    private readonly Row _primary = new(Texts.PrimaryKey);
    private readonly Row _secondary = new(Texts.SecondaryKey);
    private readonly HBoxContainer _skill = new() { Alignment = BoxContainer.AlignmentMode.End };
    private readonly TextureRect _skillIcon = new() { StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
    private readonly ColorRect _skillShade = new() { Color = CooldownShade };
    private Texture2D?[] _skillIcons = Array.Empty<Texture2D?>();
    private WeaponId? _shownHeld;
    private WeaponId? _shownHolstered;
    private bool _shownHasHolstered;
    private float _shownCooldown = -1f;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Alignment = AlignmentMode.End;

        var skills = Enum.GetValues<WeaponSkill>();
        _skillIcons = new Texture2D?[skills.Length];
        foreach (var skill in skills)
        {
            var icon = SkillCatalog.Of(skill).Icon;
            var size = SkillDefinition.IconSize;
            _skillIcons[(int)skill] = icon.Length > 0 ? Ui.Icon(icon, size, size) : null;
        }

        AddSkill();
        AddChild(_primary.Line);
        AddChild(_secondary.Line);
    }

    public void Show(in PlayerState own, long tick)
    {
        Visible = own.IsAlive;
        if (own.Weapon != _shownHeld || own.HolsteredWeapon != _shownHolstered
            || own.HasHolstered != _shownHasHolstered)
        {
            _shownHeld = own.Weapon;
            _shownHolstered = own.HolsteredWeapon;
            _shownHasHolstered = own.HasHolstered;
            ShowSlots(own);
            var skill = WeaponCatalog.Of(own.Weapon).Skill;
            _skill.Visible = skill != WeaponSkill.None;
            _skillIcon.Texture = _skillIcons[(int)skill];
            _shownCooldown = -1f;
        }

        ShowCooldown(own, tick);
    }

    private void ShowSlots(in PlayerState own)
    {
        var heldIsPrimary = WeaponCatalog.SlotOf(own.Weapon) == WeaponSlot.Primary;
        var held = heldIsPrimary ? _primary : _secondary;
        var holstered = heldIsPrimary ? _secondary : _primary;
        Fill(held, own.Weapon, 1f);
        holstered.Line.Visible = own.HasHolstered;
        if (own.HasHolstered)
        {
            Fill(holstered, own.HolsteredWeapon, HolsteredOpacity);
        }
    }

    private void Fill(Row row, WeaponId weapon, float opacity)
    {
        row.Line.Visible = true;
        row.Line.Modulate = new Color(1f, 1f, 1f, opacity);
        row.Icon.Texture = WeaponIcons.Of(weapon);
        row.Name.Text = WeaponCatalog.Of(weapon).Name;
    }

    /// <summary>The shade covers the part of the cooldown still to wait, from the top.</summary>
    private void ShowCooldown(in PlayerState own, long tick)
    {
        var cooldown = WeaponCatalog.Stats(own.Weapon).SkillCooldownTicks;
        var left = own.SkillReadyTick > tick && cooldown > 0
            ? Math.Clamp((own.SkillReadyTick - tick) / (float)cooldown, 0f, 1f)
            : 0f;
        if (left == _shownCooldown)
        {
            return;
        }

        _shownCooldown = left;
        _skillShade.AnchorBottom = left;
    }

    private void AddSkill()
    {
        _skill.MouseFilter = MouseFilterEnum.Ignore;
        var size = SkillDefinition.IconSize * SkillIconScale;
        _skillIcon.CustomMinimumSize = new Vector2(size, size);
        _skillIcon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        _skillIcon.MouseFilter = MouseFilterEnum.Ignore;
        _skillShade.MouseFilter = MouseFilterEnum.Ignore;
        _skillShade.SetAnchorsPreset(LayoutPreset.TopWide);
        _skillIcon.AddChild(_skillShade);
        _skill.AddChild(Ui.Label(Texts.SkillKey, KeySize));
        _skill.AddChild(_skillIcon);
        _skill.Visible = false;
        AddChild(_skill);
    }

    /// <summary>One slot's line: its key, the weapon's silhouette, its name.</summary>
    private sealed class Row
    {
        public Row(string key)
        {
            Line.MouseFilter = MouseFilterEnum.Ignore;
            Line.Alignment = AlignmentMode.End;
            Line.AddChild(Ui.Label(key, KeySize));
            Icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
            Icon.MouseFilter = MouseFilterEnum.Ignore;
            Line.AddChild(Icon);
            Line.AddChild(Name);
            Line.Visible = false;
        }

        public HBoxContainer Line { get; } = new();

        public TextureRect Icon { get; } = new();

        public Label Name { get; } = Ui.Label(string.Empty, NameSize);
    }
}
