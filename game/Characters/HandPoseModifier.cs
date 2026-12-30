using Godot;

namespace Game.Characters;

/// <summary>
/// Gives the fingers the gun's grip: the bone rotations keyed at the start of its grip animation
/// (<see cref="Combat.Weapons.ViewmodelSetup.Grip"/>, <see cref="Combat.Weapons.WorldmodelSetup.Grip"/>), posed by hand
/// in the skeleton editor. Runs as the skeleton poses, after the clip, so the grip is the same whatever the clip does;
/// Godot puts the clip's pose back after drawing. Bones the grip does not key keep the clip's pose. Allocates nothing
/// per frame.
/// </summary>
[Tool]
public partial class HandPoseModifier : SkeletonModifier3D
{
    /// <summary>Both hands' finger bones, with room to spare.</summary>
    private const int MaxBones = 48;

    private readonly int[] _bones = new int[MaxBones];
    private readonly Quaternion[] _rotations = new Quaternion[MaxBones];
    private int _count;

    /// <summary>The grip taken, to take again when a rebuild of the C# code drops the rotations.</summary>
    private Animation? _grip;

    /// <summary>
    /// Takes <paramref name="grip"/>'s first keys; null leaves the clip's fingers. The modifier is under its
    /// skeleton already. Called when the held gun changes, not each frame.
    /// </summary>
    public void Use(Animation? grip)
    {
        _count = 0;
        _grip = grip;
        var skeleton = GetSkeleton();
        if (grip == null || skeleton == null)
        {
            return;
        }

        for (var track = 0; track < grip.GetTrackCount() && _count < MaxBones; track++)
        {
            if (grip.TrackGetType(track) != Animation.TrackType.Rotation3D || grip.TrackGetKeyCount(track) == 0)
            {
                continue;
            }

            var bone = skeleton.FindBone(grip.TrackGetPath(track).GetConcatenatedSubNames());
            if (bone < 0)
            {
                continue;
            }

            _bones[_count] = bone;
            _rotations[_count] = grip.RotationTrackInterpolate(track, 0.0);
            _count++;
        }
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null)
        {
            return;
        }

        // A rebuild of the C# code in the open editor keeps the count but not the rotations: zeros would squash the
        // fingers and spread NaN up the arm.
        if (_count > 0 && _rotations[0].LengthSquared() == 0f)
        {
            Use(_grip);
        }

        for (var i = 0; i < _count; i++)
        {
            skeleton.SetBonePoseRotation(_bones[i], _rotations[i]);
        }
    }
}
