namespace Game.Combat;

/// <summary>Why the held weapon's skill cannot be used now.</summary>
public enum SkillRefusal : byte
{
    None,
    Dead,
    NoSkill,
    Cooldown,
    Reloading,
}
