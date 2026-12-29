using Godot;

namespace Game.Assets;

/// <summary>
/// The character's right hand in a <see cref="WeaponType"/>'s hold scene: follows the hand bone, without the
/// character's scale, so the weapon placed under it keeps its size and its transform is the grip in the
/// hand's frame. In the editor it also poses the character in the type's idle clip, the one other players
/// hold it with, so the weapon can be fitted to the fingers by eye. Runs only in that scene; the game reads
/// the scene's data through <see cref="WeaponHold"/>.
/// </summary>
[Tool]
public partial class WeaponSocket : Node3D
{
    private Skeleton3D? _skeleton;
    private int _hand = -1;

    /// <summary>The character instance whose hand this follows.</summary>
    [Export]
    public NodePath Character { get; set; } = new();

    /// <summary>The <see cref="WeaponType"/> this scene holds, by name.</summary>
    [Export]
    public string Type { get; set; } = WeaponType.Pistol.Name;

    public override void _Ready()
    {
        var character = GetNodeOrNull<Node3D>(Character);
        _skeleton = character != null ? ModelLoader.FindSkeleton(character) : null;
        if (character == null || _skeleton == null)
        {
            return;
        }

        _hand = _skeleton.FindBone(ModelPaths.HandBone);
        var animations = ModelLoader.AddAnimations(character);
        var clip = WeaponType.Find(Type)?.IdleClip;
        if (animations != null && clip != null && animations.HasAnimation(clip))
        {
            ModelLoader.FreezeAtStart(animations, clip);
        }
    }

    public override void _Process(double delta)
    {
        if (_skeleton != null && _hand >= 0)
        {
            GlobalTransform = WeaponHold.Unscaled(_skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_hand));
        }
    }
}
