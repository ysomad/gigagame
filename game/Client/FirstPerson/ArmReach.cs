using Game.Assets;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// Puts the right hand of the first-person arm on a weapon's grip: two-bone IK from the shoulder, the hand
/// turned as the grip wants. The elbow goes where the wrist stays as straight as at rest, when the arm
/// can reach there, and the forearm takes the hand's roll, so the wrist neither bends nor twists more
/// than the grip needs. The fingers keep the pose the
/// held clip gives them, the same grip other players see; the body up to the shoulder and the arm are put
/// back to rest first, so the clip never moves the shoulder. Runs as the skeleton poses, after
/// <see cref="Target"/> was set for the frame.
/// </summary>
[Tool]
public partial class ArmReach : SkeletonModifier3D
{
    /// <summary>Keeps the arm a hair short of straight, where the elbow's direction is undefined.</summary>
    private const float Reach = 0.999f;

    /// <summary>
    /// Closer to the shoulder-hand line than this, the straight-wrist elbow gives no side to bend to.
    /// </summary>
    private const float MinBend = 0.001f;

    private int _upper = -1;
    private int _lower = -1;
    private int _hand = -1;
    private int[] _toRest = Array.Empty<int>();

    /// <summary>The elbow seen from the hand at rest, in the hand's frame without scale, in skeleton units.</summary>
    private Vector3 _elbowFromHand;
    private Transform3D _target;

    /// <summary>No pose until the first target: a zero transform has no hand turn to follow.</summary>
    private bool _hasTarget;

    /// <summary>The node <see cref="Target"/> and <see cref="Pole"/> are given in.</summary>
    public Node3D? Space { get; set; }

    /// <summary>Where the hand bone should be, in <see cref="Space"/>, without scale.</summary>
    public Transform3D Target
    {
        get => _target;
        set
        {
            _target = value;
            _hasTarget = true;
        }
    }

    /// <summary>
    /// A point in <see cref="Space"/> the elbow bends toward when the straight-wrist elbow lies on the line
    /// from the shoulder to the hand.
    /// </summary>
    public Vector3 Pole { get; set; }

    /// <summary>Finds the arm's bones; false when the skeleton lacks them.</summary>
    public bool Bind(Skeleton3D skeleton)
    {
        _upper = skeleton.FindBone(ModelPaths.UpperArmBone);
        _lower = skeleton.FindBone(ModelPaths.LowerArmBone);
        _hand = skeleton.FindBone(ModelPaths.HandBone);
        if (_upper < 0 || _lower < 0 || _hand < 0)
        {
            return false;
        }

        var toRest = new List<int> { _hand, _lower, _upper };
        for (var bone = skeleton.GetBoneParent(_upper); bone >= 0; bone = skeleton.GetBoneParent(bone))
        {
            toRest.Add(bone);
        }

        _toRest = toRest.ToArray();
        var handRest = skeleton.GetBoneGlobalRest(_hand);
        var elbowRest = skeleton.GetBoneGlobalRest(_lower).Origin;
        _elbowFromHand = handRest.Basis.Orthonormalized().Inverse() * (elbowRest - handRest.Origin);
        return true;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || Space == null || _upper < 0 || !_hasTarget)
        {
            return;
        }

        foreach (var bone in _toRest)
        {
            skeleton.ResetBonePose(bone);
        }

        var parent = skeleton.GetBoneParent(_upper);
        var parentPose = parent >= 0 ? skeleton.GetBoneGlobalPose(parent) : Transform3D.Identity;
        var upperPose = parentPose * skeleton.GetBonePose(_upper);
        var lowerLocal = skeleton.GetBonePose(_lower);
        var handLocal = skeleton.GetBonePose(_hand);
        var shoulder = upperPose.Origin;
        var elbow = (upperPose * lowerLocal).Origin;
        var wrist = (upperPose * lowerLocal * handLocal).Origin;

        var toSkeleton = skeleton.GlobalTransform.AffineInverse() * Space.GlobalTransform;
        var handTurn = (toSkeleton.Basis * Target.Basis).Orthonormalized();
        var target = toSkeleton * Target.Origin;
        var straightElbow = target + handTurn * _elbowFromHand;
        var bentElbow = Elbow(shoulder, target, straightElbow, toSkeleton * Pole, elbow.DistanceTo(shoulder),
            wrist.DistanceTo(elbow), out var hand);

        var upper = Turn(elbow - shoulder, bentElbow - shoulder) * upperPose.Basis.Orthonormalized();
        var upperTransform = new Transform3D(upper, shoulder);
        var elbowNow = (upperTransform * lowerLocal).Origin;

        // The forearm turned so the hand sits on it as at rest, then swung to point at the hand.
        var lowerRolled = handTurn * handLocal.Basis.Orthonormalized().Inverse();
        var lower = Turn(lowerRolled * handLocal.Origin, hand - elbowNow) * lowerRolled;

        var upperLocal = parentPose.Basis.Orthonormalized().Inverse() * upper;
        skeleton.SetBonePoseRotation(_upper, upperLocal.GetRotationQuaternion());
        skeleton.SetBonePoseRotation(_lower, (upper.Inverse() * lower).GetRotationQuaternion());
        skeleton.SetBonePoseRotation(_hand, (lower.Inverse() * handTurn).GetRotationQuaternion());
    }

    /// <summary>
    /// Where the elbow goes for the hand to reach <paramref name="target"/>, on the side of
    /// <paramref name="preferred"/>, else of <paramref name="pole"/>; <paramref name="hand"/> is the target
    /// pulled within reach.
    /// </summary>
    private static Vector3 Elbow(Vector3 shoulder, Vector3 target, Vector3 preferred, Vector3 pole,
        float upperLength, float lowerLength, out Vector3 hand)
    {
        var toTarget = target - shoulder;
        var distance = Mathf.Clamp(toTarget.Length(), Mathf.Abs(upperLength - lowerLength) + 0.001f,
            (upperLength + lowerLength) * Reach);
        var direction = toTarget.Normalized();
        hand = shoulder + direction * distance;
        var along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
        var away = Mathf.Sqrt(Mathf.Max(upperLength * upperLength - along * along, 0f));
        var bend = Across(preferred - shoulder, direction);
        bend = bend.LengthSquared() > MinBend * MinBend
            ? bend.Normalized()
            : Across(pole - shoulder, direction).Normalized();
        return shoulder + direction * along + bend * away;
    }

    /// <summary>The part of <paramref name="vector"/> across <paramref name="direction"/>, a unit vector.</summary>
    private static Vector3 Across(Vector3 vector, Vector3 direction) => vector - direction * vector.Dot(direction);

    private static Basis Turn(Vector3 from, Vector3 to) => new(new Quaternion(from.Normalized(), to.Normalized()));
}
