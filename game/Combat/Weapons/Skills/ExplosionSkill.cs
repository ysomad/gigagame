using Game.UI;

namespace Game.Combat.Weapons.Skills;

/// <summary>
/// The holder blows the gun up on purpose, as a mishap would (<see cref="Explosions.GunExplosion"/>): they die,
/// the gun's pieces kill whoever stands close.
/// </summary>
public static class ExplosionSkill
{
    /// <summary>A burst; see <see cref="SkillDefinition.Icon"/>.</summary>
    public const string Icon =
        "<path d='M12 1l2.2 6.3L20.5 4l-3 6 6 2-6 2 3 6-6.3-3.3L12 23l-2.2-6.3L3.5 20l3-6-6-2 6-2-3-6 6.3 3.3z'"
        + " fill='#fff'/>";

    public static readonly SkillDefinition Definition = new(WeaponSkill.Explosion, Texts.ExplosionSkill, Icon);
}
