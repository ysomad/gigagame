namespace Game.Assets;

/// <summary>
/// How much each finger of one hand bends beyond the pose the clip gives it, -1 (open) to 1 (closed), and how far the
/// thumb swings across the palm: set per gun and hand in its hold bench (<see cref="WeaponHold"/>), drawn by
/// <see cref="FingerCurl"/>. Zero leaves the clip's fingers as they are.
/// </summary>
public readonly record struct HandCurl(
    float Thumb, float Index, float Middle, float Ring, float Little, float ThumbSpread)
{
    /// <summary>The curl of finger <paramref name="finger"/>, thumb (0) to little finger (4).</summary>
    public float Of(int finger) => finger switch
    {
        0 => Thumb,
        1 => Index,
        2 => Middle,
        3 => Ring,
        _ => Little,
    };
}
