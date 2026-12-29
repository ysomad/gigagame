using Game.Assets;
using Game.Simulation;

using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// One own arm in first person (<see cref="Side"/>): the own body's character (<see cref="Body"/>) cut down at load to
/// the triangles the arm moves, so no body or head can come into view. The shoulder sits where <see cref="Viewmodel"/>
/// places it, moved ahead when the hand is out of reach; <see cref="ArmReach"/> puts the hand where it is told
/// (<see cref="Reach"/>): on the held gun, as its hold places the hand for other players too
/// (<see cref="WeaponHold"/>), and the fingers take their pose from the same clip, so the grip looks the same from both
/// sides. Real size, in the player's own color.
/// </summary>
[Tool]
public partial class ViewmodelArm : Node3D
{
    /// <summary>
    /// How much of the arm's length a hand placed by <see cref="Reach"/> may be from the shoulder: farther, the
    /// shoulder comes forward, so the hand is on the weapon and the elbow still bends a little.
    /// </summary>
    private const float ReachShare = 0.95f;

    private readonly ArmReach _reach = new();
    private readonly FingerCurl _fingers = new();
    private Node3D? _model;
    private AnimationPlayer? _animations;
    private Skeleton3D? _skeleton;
    private int _handBone = -1;
    private bool _fingersPosed;
    private Vector3 _shoulderAtOrigin;
    private float _armLength;
    private bool _ready;
    private StringName _fingerClip = WeaponType.Pistol.IdleClip;

    /// <summary>The body whose arm this is; set before the arm enters the tree.</summary>
    public BodyId Body { get; set; }

    /// <summary>Which arm; set before the arm enters the tree. The left one is placed by <see cref="Reach"/>.</summary>
    public ArmSide Side { get; set; } = ArmSide.Right;

    /// <summary>How the fingers bend beyond the clip's pose, as the held gun's hold says.</summary>
    public HandCurl Fingers
    {
        get => _fingers.Curl;
        set => _fingers.Curl = value;
    }

    /// <summary>
    /// The clip whose first frame shapes the fingers: the held weapon's idle, as other players hold it.
    /// </summary>
    public StringName FingerClip
    {
        get => _fingerClip;
        set
        {
            if (value != _fingerClip)
            {
                _fingerClip = value;
                _fingersPosed = false;
            }
        }
    }

    public override void _Ready()
    {
        var model = ModelLoader.TryLoad(ModelPaths.Character(Body));
        if (model == null)
        {
            return;
        }

        _model = ModelLoader.Turned(model, new Vector3(0f, Mathf.Pi, 0f));
        AddChild(_model);
        if (ModelLoader.FindSkeleton(model) is not { } skeleton || !_reach.Bind(skeleton, Side))
        {
            _model.QueueFree();
            _model = null;
            return;
        }

        var upperArm = skeleton.FindBone(ArmSides.UpperArm(Side));
        var armBones = MeshCut.BoneWithChildren(skeleton, upperArm);
        MeshCut.Keep(model, skeleton, armBones, keepInside: true);
        _animations = ModelLoader.AddAnimations(model);
        _shoulderAtOrigin = ToLocal(skeleton.GlobalTransform * skeleton.GetBoneGlobalRest(upperArm).Origin)
            - _model.Position;
        var elbow = ToLocal(skeleton.GlobalTransform
            * skeleton.GetBoneGlobalRest(skeleton.FindBone(ArmSides.LowerArm(Side))).Origin);
        var wrist = ToLocal(skeleton.GlobalTransform
            * skeleton.GetBoneGlobalRest(skeleton.FindBone(ArmSides.Hand(Side))).Origin);
        _armLength = (_shoulderAtOrigin + _model.Position).DistanceTo(elbow) + elbow.DistanceTo(wrist);
        _reach.Space = this;
        skeleton.AddChild(_reach);
        if (_fingers.Bind(skeleton, Side))
        {
            skeleton.AddChild(_fingers);
        }

        _skeleton = skeleton;
        _handBone = skeleton.FindBone(ArmSides.Hand(Side));
        skeleton.SkeletonUpdated += MeasureReach;
        _ready = true;
    }

    public override void _Process(double delta) => ModelLoader.HideBones(_skeleton);

    public void Paint(Color body)
    {
        if (_model != null)
        {
            ModelLoader.PaintBody(_model, body);
        }
    }

    /// <summary>
    /// Puts the hand bone at <paramref name="hand"/> in this node's space, without scale, the shoulder joint at
    /// <paramref name="shoulder"/> or, when the hand is beyond reach from there, moved straight ahead (-Z) until it is
    /// not, so it stays as low and as far aside, below the view; toward the hand when ahead is not enough. The elbow
    /// bends toward <paramref name="pole"/> when the wrist alone gives no side.
    /// </summary>
    public void Reach(Transform3D hand, Vector3 shoulder, Vector3 pole)
    {
        if (!_ready || _model == null)
        {
            return;
        }

        var reach = _armLength * ReachShare;
        var toHand = hand.Origin - shoulder;
        var across = toHand.X * toHand.X + toHand.Y * toHand.Y;
        if (toHand.Length() > reach && across < reach * reach)
        {
            shoulder.Z += toHand.Z + Mathf.Sqrt(reach * reach - across);
        }
        else if (toHand.Length() > reach)
        {
            shoulder = hand.Origin - toHand.Normalized() * reach;
        }

        _model.Position = shoulder - _shoulderAtOrigin;
        _reach.Pole = pole;
        PoseFingers();
        _reach.Target = hand;
    }

    /// <summary>
    /// How far, in meters, the hand bone was drawn last from where <see cref="Reach"/> put it: for checks. Read as the
    /// skeleton updates, the only time the reached pose can be read.
    /// </summary>
    public float ReachError { get; private set; }

    private void MeasureReach()
    {
        if (_skeleton != null && IsInsideTree())
        {
            var hand = _skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_handBone).Origin;
            ReachError = hand.DistanceTo(ToGlobal(_reach.Target.Origin));
        }
    }

    /// <summary>
    /// Stops the weapon's idle clip at the moment other players are drawn holding it at; the fingers keep
    /// that pose, the rest of the arm is set by <see cref="ArmReach"/>.
    /// </summary>
    private void PoseFingers()
    {
        var clip = _fingerClip;
        if (_animations == null || _fingersPosed || !_animations.HasAnimation(clip))
        {
            return;
        }

        _fingersPosed = true;
        ModelLoader.FreezeAtStart(_animations, clip);
    }
}
