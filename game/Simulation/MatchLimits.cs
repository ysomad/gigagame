namespace Game.Simulation;

public static class MatchLimits
{
    public const int MaxPlayers = 10;

    /// <summary>Entity ids fit 16 bits on the wire; 0 means no entity.</summary>
    public const int MaxEntityId = ushort.MaxValue;
}
