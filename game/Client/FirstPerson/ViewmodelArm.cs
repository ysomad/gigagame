using Game.Assets;
using Game.Simulation;

using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// The own right arm in first person: the own body's character (<see cref="Body"/>) cut down at load to the triangles
/// the arm moves, so no body or head can come into view. The shoulder sits where <see cref="Viewmodel"/> places it;
/// <see cref="ArmReach"/> puts the hand on the held weapon's grip, so the arm follows every weapon pose. The grip is
/// the one other players hold the weapon with (<see cref="WeaponHold"/>), and the fingers take their pose from the same
/// clip, so the grip looks the same from both sides. Real size, in the player's own color. In the editor it rereads the
/// hold now and then, so a change saved there shows live.
/// </summary>
[Tool]
public partial class ViewmodelArm : Node3D
{
    private const double EditorRereadSeconds = 1.0;

    private readonly ArmReach _reach = new();
    private Node3D? _model;
    private AnimationPlayer? _animations;
    private bool _fingersPosed;
    private Transform3D _hold;
    private Vector3 _shoulderAtOrigin;
    private double _sinceReread;
    private bool _ready;

    /// <summary>The body whose arm this is; set before the arm enters the tree.</summary>
    public BodyId Body { get; set; }

    public override void _Ready()
    {
        var model = ModelLoader.TryLoad(ModelPaths.Character(Body));
        if (model == null)
        {
            return;
        }

        _model = ModelLoader.Turned(model, new Vector3(0f, Mathf.Pi, 0f));
        AddChild(_model);
        if (ModelLoader.FindSkeleton(model) is not { } skeleton || !_reach.Bind(skeleton)
            || !WeaponHold.TryGet(Weapon.Held.Type, out _hold))
        {
            _model.QueueFree();
            _model = null;
            return;
        }

        var armBones = MeshCut.BoneWithChildren(skeleton, skeleton.FindBone(ModelPaths.UpperArmBone));
        MeshCut.Keep(model, skeleton, armBones, keepInside: true);
        _animations = ModelLoader.AddAnimations(model);
        var upperArm = skeleton.FindBone(ModelPaths.UpperArmBone);
        _shoulderAtOrigin = ToLocal(skeleton.GlobalTransform * skeleton.GetBoneGlobalRest(upperArm).Origin)
            - _model.Position;
        _reach.Space = this;
        skeleton.AddChild(_reach);
        _ready = true;
    }

    public override void _Process(double delta)
    {
        _sinceReread += delta;
        if (_ready && Engine.IsEditorHint() && _sinceReread >= EditorRereadSeconds)
        {
            _sinceReread = 0.0;
            WeaponHold.TryGet(Weapon.Held.Type, out _hold, fresh: true);
        }
    }

    /// <summary>
    /// The shoulder joint at <paramref name="shoulder"/> and the point the elbow bends toward when the
    /// wrist alone gives no side, <paramref name="pole"/>, both in this node's space.
    /// </summary>
    public void Place(Vector3 shoulder, Vector3 pole)
    {
        if (_model != null)
        {
            _model.Position = shoulder - _shoulderAtOrigin;
            _reach.Pole = pole;
        }
    }

    public void Paint(Color body)
    {
        if (_model != null)
        {
            ModelLoader.PaintBody(_model, body);
        }
    }

    /// <summary>Puts the hand on the held weapon, placed at <paramref name="weapon"/> in this node's space.</summary>
    public void Hold(Transform3D weapon)
    {
        if (_ready)
        {
            PoseFingers();
            _reach.Target = weapon * _hold.AffineInverse();
        }
    }

    /// <summary>
    /// Stops the weapon's idle clip at the moment other players are drawn holding it at; the fingers keep
    /// that pose, the rest of the arm is set by <see cref="ArmReach"/>.
    /// </summary>
    private void PoseFingers()
    {
        var clip = Weapon.Held.Type.IdleClip;
        if (_animations == null || _fingersPosed || !_animations.HasAnimation(clip))
        {
            return;
        }

        _fingersPosed = true;
        ModelLoader.FreezeAtStart(_animations, clip);
    }
}
