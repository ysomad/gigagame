namespace Game.Combat.Hits;

public enum ViewDelayRefusal : byte
{
    None,

    /// <summary>Further back than the server rewinds.</summary>
    TooOld,

    /// <summary>Far from what the server estimates; a lie or a broken clock.</summary>
    FarFromEstimate,
}
