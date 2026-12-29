using System;
using System.Collections.Generic;

using Godot;

namespace Game.Assets;

/// <summary>
/// Puts a hand on a weapon (the right on its grip, the left on its foregrip): two-bone IK from the shoulder, the hand
/// turned as the grip wants. The elbow goes where the wrist stays as straight as at rest, when the arm can reach there,
/// and the forearm takes the hand's roll, so the wrist neither bends nor twists more than the grip needs. The fingers
/// keep the pose the clip gives them. The arm is put back to rest first; with <see cref="RestBody"/> the body up to
/// the shoulder too, so the clip never moves the shoulder (the first-person arm). On a whole character the target
/// follows a bone of the body (<see cref="Anchor"/>), so the hands stay on a weapon the chest carries. Runs as the
/// skeleton poses, after <see cref="Target"/> was set.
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
    private int _anchor = -1;
    private int[] _bodyToRest = Array.Empty<int>();

    /// <summary>The elbow seen from the hand at rest, in the hand's frame without scale, in skeleton units.</summary>
    private Vector3 _elbowFromHand;
    private Transform3D _target;

    /// <summary>No pose until the first target: a zero transform has no hand turn to follow.</summary>
    private bool _hasTarget;

    /// <summary>The node <see cref="Target"/> and <see cref="Pole"/> are given in.</summary>
    public Node3D? Space { get; set; }

    /// <summary>Puts the body up to the shoulder back to rest before reaching, not only the arm.</summary>
    public bool RestBody { get; set; } = true;

    /// <summary>
    /// Where the hand bone should be, in <see cref="Space"/> without scale; with an <see cref="Anchor"/>, in the
    /// anchor bone's frame without scale, in <see cref="Space"/>'s units.
    /// </summary>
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

    /// <summary>
    /// How much the elbow bends toward <see cref="Pole"/> rather than where the wrist stays straight, 0 to 1: a hand
    /// held close to the body bends it down against the side, where an elbow held out looks right.
    /// </summary>
    public float PoleWeight { get; set; }

    /// <summary>Finds <paramref name="side"/>'s arm bones; false when the skeleton lacks them.</summary>
    public bool Bind(Skeleton3D skeleton, ArmSide side = ArmSide.Right)
    {
        _upper = skeleton.FindBone(ArmSides.UpperArm(side));
        _lower = skeleton.FindBone(ArmSides.LowerArm(side));
        _hand = skeleton.FindBone(ArmSides.Hand(side));
        if (_upper < 0 || _lower < 0 || _hand < 0)
        {
            return false;
        }

        var body = new List<int>();
        for (var bone = skeleton.GetBoneParent(_upper); bone >= 0; bone = skeleton.GetBoneParent(bone))
        {
            body.Add(bone);
        }

        _bodyToRest = body.ToArray();
        var handRest = skeleton.GetBoneGlobalRest(_hand);
        var elbowRest = skeleton.GetBoneGlobalRest(_lower).Origin;
        _elbowFromHand = handRest.Basis.Orthonormalized().Inverse() * (elbowRest - handRest.Origin);
        return true;
    }

    /// <summary>Gives <see cref="Target"/> in <paramref name="bone"/>'s frame from now on.</summary>
    public void Anchor(Skeleton3D skeleton, string bone) => _anchor = skeleton.FindBone(bone);

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || Space == null || !Space.IsInsideTree() || _upper < 0 || !_hasTarget)
        {
            return;
        }

        skeleton.ResetBonePose(_hand);
        skeleton.ResetBonePose(_lower);
        skeleton.ResetBonePose(_upper);
        if (RestBody)
        {
            foreach (var bone in _bodyToRest)
            {
                skeleton.ResetBonePose(bone);
            }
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
        var frame = _anchor >= 0
            ? WeaponHold.Unscaled(toSkeleton.AffineInverse() * skeleton.GetBoneGlobalPose(_anchor))
            : Transform3D.Identity;
        var handTurn = (toSkeleton.Basis * frame.Basis * Target.Basis).Orthonormalized();
        var target = toSkeleton * (frame * Target.Origin);
        var straightElbow = target + handTurn * _elbowFromHand;
        var bentElbow = Elbow(shoulder, target, straightElbow, toSkeleton * Pole, PoleWeight,
            elbow.DistanceTo(shoulder), wrist.DistanceTo(elbow), out var hand);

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
    /// <paramref name="preferred"/>, turned <paramref name="poleWeight"/> of the way to <paramref name="pole"/>'s side,
    /// and on the pole's side when the preferred one gives none; <paramref name="hand"/> is the target pulled within
    /// reach.
    /// </summary>
    private static Vector3 Elbow(Vector3 shoulder, Vector3 target, Vector3 preferred, Vector3 pole, float poleWeight,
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
        var poleBend = Across(pole - shoulder, direction).Normalized();
        bend = bend.LengthSquared() > MinBend * MinBend ? bend.Normalized().Slerp(poleBend, poleWeight) : poleBend;
        return shoulder + direction * along + bend * away;
    }

    /// <summary>The part of <paramref name="vector"/> across <paramref name="direction"/>, a unit vector.</summary>
    private static Vector3 Across(Vector3 vector, Vector3 direction) => vector - direction * vector.Dot(direction);

    private static Basis Turn(Vector3 from, Vector3 to) => new(new Quaternion(from.Normalized(), to.Normalized()));
}
