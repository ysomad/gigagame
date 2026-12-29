using Game.UI;

namespace Game.Combat.Weapons.Skills;

/// <summary>The one place skills are listed: one entry per <see cref="WeaponSkill"/>, in its order.</summary>
public static class SkillCatalog
{
    private static readonly SkillDefinition[] All =
    {
        new(WeaponSkill.None, string.Empty, string.Empty),
        ExplosionSkill.Definition,
    };

    public static SkillDefinition Of(WeaponSkill skill) => All[(int)skill];
}
