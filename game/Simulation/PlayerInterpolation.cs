using Game.Simulation.Packing;
using Game.Simulation.Poses;

using System;

namespace Game.Simulation;

/// <summary>
/// The one way to blend two states of a player: the client draws others with it, and the server
/// rewinds hitboxes with it, so both build the same pose.
/// </summary>
public static class PlayerInterpolation
{
    /// <summary>
    /// How far behind the newest snapshot others are drawn: three snapshot intervals, so one lost snapshot still
    /// leaves two to draw between. The server's lag compensation assumes the same delay.
    /// </summary>
    public const int InterpolationDelayTicks = SimulationRate.TicksPerSnapshot * 3;

    /// <summary>
    /// Position, velocity, yaw and pose blended; everything else from <paramref name="to"/>. Never blends two
    /// lives or a death: then <paramref name="to"/> as it is.
    /// </summary>
    public static PlayerState Lerp(in PlayerState from, in PlayerState to, float fraction)
    {
        var result = to;
        if (from.SpawnSerial != to.SpawnSerial || from.LifeState != to.LifeState)
        {
            return result;
        }

        result.Position = from.Position.Lerp(to.Position, fraction);
        result.Velocity = from.Velocity.Lerp(to.Velocity, fraction);
        result.Yaw = YawAngle.Lerp(from.Yaw, to.Yaw, fraction);
        result.Pose = Lerp(from.Pose, to.Pose, fraction);
        return result;
    }

    /// <summary>
    /// The phase blended within the same clip, the short way round a loop; the blend between clips likewise.
    /// A different clip is taken from <paramref name="to"/>.
    /// </summary>
    private static PlayerPose Lerp(in PlayerPose from, in PlayerPose to, float fraction)
    {
        var result = to;
        if (from.Clip != to.Clip)
        {
            return result;
        }

        result.Phase = YawAngle.Lerp(from.Phase, to.Phase, fraction);
        if (to.BlendTicks > 0 && from.BlendTicks > 0 && from.FromClip == to.FromClip)
        {
            result.BlendTicks = (byte)MathF.Round(from.BlendTicks + (to.BlendTicks - from.BlendTicks) * fraction);
        }

        return result;
    }
}
