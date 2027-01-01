using Game.Assets;

using Godot;

namespace Game.Characters;

/// <summary>
/// One arm reaching for a node, with Godot's own modifiers under the skeleton: two-bone IK from the upper arm puts the
/// wrist on the hand node, the elbow bending toward the elbow node, the forearm rolls to the hand's twist
/// (<see cref="ForearmRoll"/>), then the hand takes the hand node's turn. Both are nodes placed by eye
/// (<see cref="Combat.Weapons.ViewmodelSetup"/>, <see cref="Combat.Weapons.WorldmodelSetup"/>), so moving one moves
/// the arm, in the editor as in the game.
/// Drawn only: hitboxes keep the clip's arms.
/// </summary>
public sealed class ArmRig
{
    /// <summary>
    /// How much of the arm's length a hand may be from its shoulder: farther, something gives (the first-person
    /// shoulder comes forward, another player's gun comes back), so the hand is on the gun and the elbow still bends.
    /// </summary>
    public const float ReachShare = 0.95f;

    private readonly TwoBoneIK3D _reach = new();
    private readonly ForearmRoll _roll = new();
    private readonly CopyTransformModifier3D _turn = new();

    private ArmRig(Skeleton3D skeleton, string upperArm, string lowerArm, string hand)
    {
        _reach.SetSettingCount(1);
        _reach.SetRootBoneName(0, upperArm);
        _reach.SetMiddleBoneName(0, lowerArm);
        _reach.SetEndBoneName(0, hand);
        _roll.HandBone = hand;
        _turn.SetSettingCount(1);
        _turn.SetApplyBoneName(0, hand);
        _turn.SetReferenceType(0, BoneConstraint3D.ReferenceType.Node);
        _turn.SetCopyPosition(0, false);
        _turn.SetCopyScale(0, false);
        _turn.SetCopyRotation(0, true);
        skeleton.AddChild(_reach);
        skeleton.AddChild(_roll);
        skeleton.AddChild(_turn);
    }

    public static ArmRig Right(Skeleton3D skeleton) =>
        new(skeleton, ModelPaths.UpperArmBone, ModelPaths.LowerArmBone, ModelPaths.HandBone);

    public static ArmRig Left(Skeleton3D skeleton) =>
        new(skeleton, ModelPaths.LeftUpperArmBone, ModelPaths.LeftLowerArmBone, ModelPaths.LeftHandBone);

    /// <summary>
    /// How far a hand may be from its shoulder joint, in skeleton space at rest: the arm's length, a little bent.
    /// </summary>
    public static float Reach(Skeleton3D skeleton, string upperArm, string hand)
    {
        var handBone = skeleton.FindBone(hand);
        var shoulder = skeleton.GetBoneGlobalRest(skeleton.FindBone(upperArm)).Origin;
        var elbow = skeleton.GetBoneGlobalRest(skeleton.GetBoneParent(handBone)).Origin;
        var wrist = skeleton.GetBoneGlobalRest(handBone).Origin;
        return (shoulder.DistanceTo(elbow) + elbow.DistanceTo(wrist)) * ReachShare;
    }

    /// <summary>How much the arm reaches for its target, 0 (the clip's arm) to 1.</summary>
    public float Influence
    {
        get => _reach.Influence;
        set
        {
            _reach.Influence = value;
            _roll.Influence = value;
            _turn.Influence = value;
        }
    }

    public bool Active
    {
        get => _reach.Active;
        set
        {
            _reach.Active = value;
            _roll.Active = value;
            _turn.Active = value;
        }
    }

    /// <summary>
    /// The hand bone goes to <paramref name="hand"/>, turned as it is, the elbow bends toward <paramref name="elbow"/>.
    /// Both are inside the tree, as the skeleton is. Called when the held gun changes, not each frame.
    /// </summary>
    public void Aim(Node3D hand, Node3D elbow)
    {
        _reach.SetTargetNode(0, _reach.GetPathTo(hand));
        _reach.SetPoleNode(0, _reach.GetPathTo(elbow));
        _roll.Target = hand;
        _turn.SetReferenceNode(0, _turn.GetPathTo(hand));
    }
}
