namespace Game.Simulation.Poses;

/// <summary>
/// Where a player's body is in its clips: the clip that plays and how far through it, and while a change of
/// clip blends, the clip it came from, frozen where it was left. The hitboxes and the drawn body are both
/// built from it, so they match. Phases are 16-bit fractions of the clip and wrap like a loop.
/// </summary>
public struct PlayerPose
{
    /// <summary>A whole clip in phase steps.</summary>
    public const int PhaseSteps = ushort.MaxValue + 1;

    public PoseClip Clip { get; set; }

    public ushort Phase { get; set; }

    /// <summary>The clip blended out; matters only while <see cref="BlendTicks"/> is above zero.</summary>
    public PoseClip FromClip { get; set; }

    public ushort FromPhase { get; set; }

    /// <summary>Ticks left of the blend from <see cref="FromClip"/>; 0 when none.</summary>
    public byte BlendTicks { get; set; }

    public readonly float PhaseFraction => ToFraction(Phase);

    public readonly float FromPhaseFraction => ToFraction(FromPhase);

    /// <summary>How much <see cref="FromClip"/> still shows, 0 to 1.</summary>
    public readonly float FromWeight => (float)BlendTicks / PlayerAnimation.BlendTicks;

    private static float ToFraction(ushort phase) => phase / (float)PhaseSteps;
}
