using Godot;

namespace Game.Assets;

/// <summary>
/// Bends one hand's fingers beyond the pose the clip gives them, as <see cref="Curl"/> says: each joint turns about its
/// own hinge, the line across the finger in the palm's plane, so the finger closes toward the palm whatever pose the
/// clip left it in; the thumb also swings across the palm. Runs as the skeleton poses; Godot puts the clip's pose back
/// after drawing, so the bend never adds up frame over frame.
/// </summary>
[Tool]
public partial class FingerCurl : SkeletonModifier3D
{
    private const int FingerCount = 5;
    private const int JointCount = 3;
    private const int Thumb = 0;

    /// <summary>Radians each joint bends at a curl of 1: the thumb's, then the other fingers', knuckle out.</summary>
    private static readonly float[] ThumbBend = { 0.4f, 0.8f, 1.0f };

    private static readonly float[] FingerBend = { 1.4f, 1.6f, 1.2f };

    /// <summary>Radians the thumb swings across the palm at a spread of 1.</summary>
    private const float ThumbSwing = 0.8f;

    private readonly int[] _bones = new int[FingerCount * JointCount];

    /// <summary>Each joint's hinge in the bone's own frame.</summary>
    private readonly Vector3[] _hinges = new Vector3[FingerCount * JointCount];

    /// <summary>The axis the thumb swings across the palm about, in its first bone's frame.</summary>
    private Vector3 _swing;

    private bool _bound;

    public HandCurl Curl { get; set; }

    /// <summary>
    /// Finds <paramref name="side"/>'s finger bones and their hinges at rest; false when the skeleton lacks them.
    /// </summary>
    public bool Bind(Skeleton3D skeleton, ArmSide side)
    {
        var fingers = ArmSides.Fingers(side);
        var hand = skeleton.FindBone(ArmSides.Hand(side));
        for (var finger = 0; finger < FingerCount; finger++)
        {
            for (var joint = 0; joint < JointCount; joint++)
            {
                _bones[finger * JointCount + joint] = skeleton.FindBone(fingers[finger][joint]);
                if (_bones[finger * JointCount + joint] < 0)
                {
                    return false;
                }
            }
        }

        if (hand < 0)
        {
            return false;
        }

        // The palm's normal, out of the palm: across the knuckles, then back along the hand; mirrored on the left.
        var wrist = skeleton.GetBoneGlobalRest(hand).Origin;
        var index = skeleton.GetBoneGlobalRest(_bones[1 * JointCount]).Origin;
        var little = skeleton.GetBoneGlobalRest(_bones[4 * JointCount]).Origin;
        var palm = (index - wrist).Cross(little - wrist).Normalized();
        if (side == ArmSide.Left)
        {
            palm = -palm;
        }

        for (var finger = 0; finger < FingerCount; finger++)
        {
            for (var joint = 0; joint < JointCount; joint++)
            {
                var bone = _bones[finger * JointCount + joint];
                var hinge = Along(skeleton, finger, joint).Cross(palm).Normalized();
                _hinges[finger * JointCount + joint] = ToBone(skeleton, bone, hinge);
            }
        }

        _swing = ToBone(skeleton, _bones[Thumb], palm);
        _bound = true;
        return true;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || !_bound)
        {
            return;
        }

        for (var finger = 0; finger < FingerCount; finger++)
        {
            var curl = Curl.Of(finger);
            var bends = finger == Thumb ? ThumbBend : FingerBend;
            for (var joint = 0; joint < JointCount; joint++)
            {
                var angle = curl * bends[joint];
                if (finger == Thumb && joint == 0)
                {
                    Turn(skeleton, _bones[Thumb], _swing, Curl.ThumbSpread * ThumbSwing);
                }

                Turn(skeleton, _bones[finger * JointCount + joint], _hinges[finger * JointCount + joint], angle);
            }
        }
    }

    /// <summary>
    /// Turns <paramref name="bone"/> about <paramref name="axis"/>, in its own frame, from its pose now.
    /// </summary>
    private static void Turn(Skeleton3D skeleton, int bone, Vector3 axis, float angle)
    {
        if (angle == 0f || axis == Vector3.Zero)
        {
            return;
        }

        skeleton.SetBonePoseRotation(bone, skeleton.GetBonePoseRotation(bone) * new Quaternion(axis, angle));
    }

    /// <summary>Which way joint <paramref name="joint"/> of a finger points at rest: to the next joint.</summary>
    private Vector3 Along(Skeleton3D skeleton, int finger, int joint)
    {
        var from = joint < JointCount - 1 ? joint : joint - 1;
        var start = skeleton.GetBoneGlobalRest(_bones[finger * JointCount + from]).Origin;
        var end = skeleton.GetBoneGlobalRest(_bones[finger * JointCount + from + 1]).Origin;
        return (end - start).Normalized();
    }

    /// <summary>
    /// <paramref name="direction"/>, in the skeleton at rest, in <paramref name="bone"/>'s own frame.
    /// </summary>
    private static Vector3 ToBone(Skeleton3D skeleton, int bone, Vector3 direction) =>
        (skeleton.GetBoneGlobalRest(bone).Basis.Orthonormalized().Inverse() * direction).Normalized();
}
