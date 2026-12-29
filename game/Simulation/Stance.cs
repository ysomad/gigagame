namespace Game.Simulation;

/// <summary>Body pose; sets the hull height and the eye.</summary>
public enum Stance : byte
{
    Standing,
    Sliding,
    Crouching,

    /// <summary>Low like a slide but slow: a slide ended where a crouch does not fit.</summary>
    Crawling,
}
