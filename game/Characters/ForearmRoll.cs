using Godot;

namespace Game.Characters;

/// <summary>
/// Rolls the forearm about the line from elbow to wrist to the hand node's twist, as a real forearm turns the hand
/// over: the wrist then only bends, never wrings. Runs after the two-bone IK has placed the arm and before the hand
/// takes the node's turn (<see cref="ArmRig"/>); about that line the roll leaves the wrist where it is. Allocates
/// nothing per frame.
/// </summary>
[Tool]
public partial class ForearmRoll : SkeletonModifier3D
{
    private int _lowerArm = -1;
    private int _hand = -1;

    /// <summary>The forearm bone rolled, its child the hand bone.</summary>
    public string HandBone { get; set; } = "";

    /// <summary>Where the hand goes and how it is turned; null leaves the forearm.</summary>
    public Node3D? Target { get; set; }

    /// <summary>
    /// The twist of <paramref name="turn"/> about <paramref name="axis"/>, a unit vector in its frame: what is left
    /// is the bend.
    /// </summary>
    public static Quaternion Twist(Quaternion turn, Vector3 axis)
    {
        var along = axis * axis.Dot(new Vector3(turn.X, turn.Y, turn.Z));
        var twist = new Quaternion(along.X, along.Y, along.Z, turn.W);
        var length = twist.Length();
        return length > 1e-6f ? twist / length : Quaternion.Identity;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || Target == null || !Target.IsInsideTree())
        {
            return;
        }

        if (_hand < 0)
        {
            _hand = skeleton.FindBone(HandBone);
            _lowerArm = _hand >= 0 ? skeleton.GetBoneParent(_hand) : -1;
            if (_lowerArm < 0)
            {
                _hand = -1;
                return;
            }
        }

        // A degenerate pose (an arm squashed to a point, a marker scaled to zero) has no turn to roll to.
        var lowerPose = skeleton.GetBoneGlobalPose(_lowerArm).Basis;
        if (!IsTurnable(lowerPose) || !IsTurnable(skeleton.GlobalBasis) || !IsTurnable(Target.GlobalBasis))
        {
            return;
        }

        var lower = lowerPose.Orthonormalized();
        var wanted = (skeleton.GlobalBasis.Orthonormalized().Inverse() * Target.GlobalBasis.Orthonormalized())
            .GetRotationQuaternion();
        var rest = skeleton.GetBoneRest(_hand);
        var turn = rest.Basis.GetRotationQuaternion();
        var local = turn.Inverse() * lower.GetRotationQuaternion().Inverse() * wanted;

        // About the forearm's line to the wrist, seen from the hand at rest.
        var line = turn.Inverse() * rest.Origin.Normalized();
        var roll = turn * Twist(local, line) * turn.Inverse();

        if (!roll.IsFinite())
        {
            return;
        }

        skeleton.SetBonePoseRotation(_lowerArm, skeleton.GetBonePoseRotation(_lowerArm) * roll);
    }

    /// <summary>Finite and not flat: it has a turn to take.</summary>
    private static bool IsTurnable(Basis basis) => basis.IsFinite() && !Mathf.IsZeroApprox(basis.Determinant());
}
