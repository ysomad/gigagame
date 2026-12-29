namespace Game.Combat.Weapons.Skills;

/// <summary>
/// Everything one skill is apart from its weapon: its name and its HUD icon. Which weapon has it, and its cooldown
/// there, come from the weapon (<see cref="WeaponDefinition.Skill"/>, <see cref="WeaponStats.SkillCooldownTicks"/>).
/// </summary>
public sealed class SkillDefinition
{
    public const int IconSize = 24;

    public SkillDefinition(WeaponSkill id, string name, string icon)
    {
        Id = id;
        Name = name;
        Icon = icon;
    }

    public WeaponSkill Id { get; }

    /// <summary>Shown to the player, translated.</summary>
    public string Name { get; }

    /// <summary>White SVG shapes in an <see cref="IconSize"/> square; empty for no skill.</summary>
    public string Icon { get; }
}
