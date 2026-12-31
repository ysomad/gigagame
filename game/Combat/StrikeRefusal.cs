namespace Game.Combat;

/// <summary>Why a strike cannot be made now.</summary>
public enum StrikeRefusal : byte
{
    None,
    Dead,
    /// <summary>The last strike's cooldown, or its kick, is not over.</summary>
    Cooldown,
}
