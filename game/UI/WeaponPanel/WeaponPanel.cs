using Game.Combat;
using Game.Combat.Weapons;
using Game.Combat.Weapons.Skills;
using Game.Settings;
using Game.Simulation;

using System;

using Godot;

namespace Game.UI;

/// <summary>
/// The weapons carried, bottom right above the ammo: a row per slot (its key, the weapon's silhouette and name), the
/// one in hand bright, the holstered one dim, an empty slot hidden; and above them the strike and the held weapon's
/// skill, if it has one, each with its key and a shade that drains as its cooldown runs out. Changes only when a value
/// does.
/// </summary>
public partial class WeaponPanel : VBoxContainer
{
    private const int SkillIconScale = 2;
    private const float HolsteredOpacity = 0.4f;

    private Row _primary = null!;
    private Row _secondary = null!;
    private Ability _skill = null!;
    private Ability _strike = null!;
    private Texture2D?[] _skillIcons = Array.Empty<Texture2D?>();
    private WeaponId? _shownHeld;
    private WeaponId? _shownHolstered;
    private bool _shownHasHolstered;

    public override void _Ready()
    {
        var skills = Enum.GetValues<WeaponSkill>();
        _skillIcons = new Texture2D?[skills.Length];
        foreach (var skill in skills)
        {
            var icon = SkillCatalog.Of(skill).Icon;
            var size = SkillDefinition.IconSize;
            _skillIcons[(int)skill] = icon.Length > 0 ? Ui.Icon(icon, size, size) : null;
        }

        _primary = new Row(this, "Primary", InputActions.PrimarySlot);
        _secondary = new Row(this, "Secondary", InputActions.SecondarySlot);
        _skill = new Ability(this, "Skill", InputActions.Skill);
        _strike = new Ability(this, "Strike", InputActions.Strike);
        _strike.Icon.Texture = Ui.Icon(StrikeRules.Icon, SkillDefinition.IconSize, SkillDefinition.IconSize);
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
            _skill.Line.Visible = skill != WeaponSkill.None;
            _skill.Icon.Texture = _skillIcons[(int)skill];
        }

        _skill.ShowCooldown(own.SkillReadyTick, WeaponCatalog.Stats(own.Weapon).SkillCooldownTicks, tick);
        _strike.ShowCooldown(own.StrikeReadyTick, WeaponSettings.StrikeCooldownTicks, tick);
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

    /// <summary>A strike or a skill: its key, its icon, a shade over the part of the cooldown still to wait.</summary>
    private sealed class Ability
    {
        private readonly ColorRect _shade;
        private float _shown = -1f;

        public Ability(Node panel, string name, StringName action)
        {
            Line = panel.GetNode<HBoxContainer>("%" + name);
            Icon = panel.GetNode<TextureRect>("%" + name + "Icon");
            _shade = panel.GetNode<ColorRect>("%" + name + "Shade");
            var size = SkillDefinition.IconSize * SkillIconScale;
            Icon.CustomMinimumSize = new Vector2(size, size);
            panel.GetNode<Label>("%" + name + "Key").Text = InputActions.KeyLabel(action);
        }

        public HBoxContainer Line { get; }

        public TextureRect Icon { get; }

        /// <summary>The shade drains from the bottom up as <paramref name="readyTick"/> comes.</summary>
        public void ShowCooldown(long readyTick, int cooldownTicks, long tick)
        {
            var left = readyTick > tick && cooldownTicks > 0
                ? Math.Clamp((readyTick - tick) / (float)cooldownTicks, 0f, 1f)
                : 0f;
            if (left == _shown)
            {
                return;
            }

            _shown = left;
            _shade.AnchorBottom = left;
        }
    }

    /// <summary>One slot's line: its key, the weapon's silhouette, its name.</summary>
    private sealed class Row
    {
        public Row(Node panel, string name, StringName action)
        {
            Line = panel.GetNode<HBoxContainer>("%" + name);
            Icon = panel.GetNode<TextureRect>("%" + name + "Icon");
            Name = panel.GetNode<Label>("%" + name + "Name");
            panel.GetNode<Label>("%" + name + "Key").Text = InputActions.KeyLabel(action);
        }

        public HBoxContainer Line { get; }

        public TextureRect Icon { get; }

        public Label Name { get; }
    }
}
