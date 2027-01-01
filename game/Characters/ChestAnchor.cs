using Game.Assets;

using Godot;

namespace Game.Characters;

/// <summary>
/// Puts <see cref="Anchor"/> where the upper chest bone is, keeping the anchor's own turn: the held gun rides the
/// clip's crouch, lean and step, yet points where the character faces whatever the clip twists the torso to. Runs as
/// the skeleton poses, before the arms reach for the gun, so nothing lags a frame. Allocates nothing per frame.
/// </summary>
[Tool]
public partial class ChestAnchor : SkeletonModifier3D
{
    private int _bone = -1;

    /// <summary>The node placed; its parent faces as the character does.</summary>
    public Node3D? Anchor { get; set; }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || Anchor == null || !Anchor.IsInsideTree())
        {
            return;
        }

        if (_bone < 0)
        {
            _bone = skeleton.FindBone(ModelPaths.UpperChestBone);
            if (_bone < 0)
            {
                return;
            }
        }

        Anchor.GlobalPosition = skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(_bone).Origin;
    }
}
