namespace Game.Server;

public enum InputRejection : byte
{
    None,

    /// <summary>The server already simulated that tick; the input came too late.</summary>
    AlreadySimulated,

    /// <summary>Further ahead than any honest client runs.</summary>
    TooFarAhead,
}
