using Game.Combat.Weapons;
using Game.Simulation;
using Game.Simulation.Poses;

using Godot;

namespace Game.Assets;

/// <summary>
/// The strike's clip, a front kick with the left leg, built at load: the animation files have none. It is
/// <see cref="ModelPaths.KickBaseClip"/>'s first moments with the kicking leg and the hips turned from that clip's
/// first pose; the right thigh turns back as the hips lean, so its foot stays planted, and the arms keep the gun. It
/// lasts as long as a strike holds the body (<see cref="WeaponSettings.StrikeRecoveryTicks"/>), so the clip, the
/// block and the camera's jolt agree.
/// </summary>
public static class KickClip
{
    // As parts of its time: the knee comes up, the leg snaps out (the impact, as in the viewmodel's timing), holds,
    // folds back and comes down. Keys fall on the pose bank's frames, so its slerp between them is the drawn body.
    private const float ChamberAt = 0.18f;
    private const float ImpactAt = 0.3f;
    private const float HoldUntil = 0.42f;
    private const float RechamberAt = 0.62f;

    // Turns about each bone's own X axis, radians: positive swings the thigh forward and bends the knee, negative
    // leans the hips back.
    private const float ThighChambered = 1.35f;
    private const float ThighOut = 1.33f;
    private const float KneeChambered = 1.7f;
    private const float KneeOut = 0f;
    private const float FootOut = 0.3f;
    private const float HipsLean = -0.1f;

    private static readonly float[] Times = { 0f, ChamberAt, ImpactAt, HoldUntil, RechamberAt, 1f };

    /// <summary>The kick, or null when <paramref name="library"/> lacks the clip it starts from.</summary>
    public static Animation? Build(AnimationLibrary library)
    {
        if (!library.HasAnimation(ModelPaths.KickBaseClip))
        {
            return null;
        }

        var kick = (Animation)library.GetAnimation(ModelPaths.KickBaseClip).Duplicate(true);
        kick.LoopMode = Animation.LoopModeEnum.None;
        kick.Length = Mathf.Max(SimulationRate.ToSeconds(WeaponSettings.StrikeRecoveryTicks), 0.05f);
        Turn(kick, ModelPaths.LeftUpperLegBone, 0f, ThighChambered, ThighOut, ThighOut, ThighChambered, 0f);
        Turn(kick, ModelPaths.LeftLowerLegBone, 0f, KneeChambered, KneeOut, KneeOut, KneeChambered, 0f);
        Turn(kick, ModelPaths.LeftFootBone, 0f, 0f, FootOut, FootOut, 0f, 0f);
        Turn(kick, ModelPaths.HipsBone, 0f, HipsLean * 0.5f, HipsLean, HipsLean, HipsLean * 0.5f, 0f);
        // The thigh's X runs opposite the hips': the same turn undoes the lean.
        Turn(kick, ModelPaths.RightUpperLegBone, 0f, HipsLean * 0.5f, HipsLean, HipsLean, HipsLean * 0.5f, 0f);
        return kick;
    }

    /// <summary>
    /// Replaces <paramref name="bone"/>'s rotation keys with its first pose turned about its own X by each angle,
    /// one per <see cref="Times"/>.
    /// </summary>
    private static void Turn(Animation clip, string bone, params float[] angles)
    {
        var track = RotationTrack(clip, bone);
        if (track < 0)
        {
            GD.PushWarning("Kick: no rotation track for ", bone);
            return;
        }

        var rest = clip.RotationTrackInterpolate(track, 0.0);
        for (var key = clip.TrackGetKeyCount(track) - 1; key >= 0; key--)
        {
            clip.TrackRemoveKey(track, key);
        }

        var steps = PoseBank.FrameCount((float)clip.Length) - 1;
        for (var i = 0; i < Times.Length; i++)
        {
            var time = Mathf.Round(Times[i] * steps) * clip.Length / steps;
            clip.RotationTrackInsertKey(track, time, rest * new Quaternion(Vector3.Right, angles[i]));
        }
    }

    private static int RotationTrack(Animation clip, string bone)
    {
        for (var track = 0; track < clip.GetTrackCount(); track++)
        {
            if (clip.TrackGetType(track) == Animation.TrackType.Rotation3D
                && clip.TrackGetPath(track).GetConcatenatedSubNames() == bone)
            {
                return track;
            }
        }

        return -1;
    }
}
