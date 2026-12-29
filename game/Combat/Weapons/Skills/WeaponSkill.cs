namespace Game.Combat.Weapons.Skills;

/// <summary>
/// What a weapon does on the skill key; most do nothing. <see cref="SkillCatalog"/> says what each is.
/// </summary>
public enum WeaponSkill : byte
{
    None,

    /// <summary>The holder blows the gun up on purpose; see <see cref="ExplosionSkill"/>.</summary>
    Explosion,
}
