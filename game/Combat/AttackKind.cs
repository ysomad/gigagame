namespace Game.Combat;

/// <summary>What a tick's attack was, if any.</summary>
public enum AttackKind : byte
{
    None,
    Shot,

    /// <summary>The held weapon's skill (<see cref="Weapons.Skills.WeaponSkill"/>), used on its key.</summary>
    Skill,

    /// <summary>A blow on its own key with whatever is in hand: hurts and knocks back whom it reaches.</summary>
    Strike,

    /// <summary>
    /// A projectile exploding (<see cref="Projectiles.ProjectileFlight"/>): hurts and throws whom it reaches, its
    /// shooter too.
    /// </summary>
    Blast,
}
