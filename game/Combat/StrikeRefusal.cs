namespace Game.Combat;

/// <summary>Why a strike cannot be made now.</summary>
public enum StrikeRefusal : byte
{
    None,
    Dead,
    Cooldown,
}
