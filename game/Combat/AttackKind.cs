namespace Game.Combat;

/// <summary>What a tick's attack was, if any.</summary>
public enum AttackKind : byte
{
    None,
    Shot,

    /// <summary>The held weapon's skill (<see cref="Weapons.Skills.WeaponSkill"/>), used on its key.</summary>
    Skill,
}
