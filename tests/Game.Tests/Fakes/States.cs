using Game.Simulation;

namespace Game.Tests.Fakes;

public static class States
{
    /// <summary>
    /// The state with its pose cleared, to compare players at rest: the client runs ticks ahead of the server
    /// and an idle body keeps playing its clip, so the phases differ while everything else agrees.
    /// </summary>
    public static PlayerState WithoutPose(this PlayerState state)
    {
        state.Pose = default;
        return state;
    }
}
