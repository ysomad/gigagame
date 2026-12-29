using Game.Client.FirstPerson;
using Game.Combat.Weapons;
using Game.Simulation;

using System;

using Godot;

namespace Game.Assets.Holds;

/// <summary>
/// How one gun is held, in first person and by other players, each view placed on its own: a scene per gun named as
/// its <see cref="WeaponId"/> (<see cref="ModelPaths.Hold"/>), every place in it a node dragged in the editor.
/// First person: the gun at the origin (<see cref="GunNode"/>) and on it the wrists (<see cref="RightHandMarker"/>,
/// <see cref="LeftHandMarker"/> on a gun held in both hands); the eye around it at the hip
/// (<see cref="FirstPersonNode"/>) with, in the eye's space, the scoped sight distance, both shoulders and where the
/// elbows bend toward.
/// Other players (<see cref="ThirdPersonNode"/>, the character's space, facing -Z): the gun on an anchor kept at the
/// upper chest bone, facing as the character does (<see cref="ChestNode"/>, <see cref="ChestAnchor"/>), its own wrists
/// on it, and where the elbows bend toward.
/// The fingers' grips, one per view, keyed in the skeleton editor on the third-person character into
/// <see cref="HandPoseNode"/>'s animations (<see cref="GripAnimation"/>, <see cref="ThirdPersonGripAnimation"/>).
/// In the editor it draws both views live, through the code the game draws them with; what it adds is never saved.
/// The game takes an instance without the editor's parts (<see cref="Instantiate"/>).
/// </summary>
[Tool]
public partial class WeaponHold : Node3D
{
    public const string GunNode = "Gun";
    public const string RightHandMarker = "RightHand";
    public const string LeftHandMarker = "LeftHand";
    public const string FirstPersonNode = "FirstPerson";

    // Under FirstPerson, in the eye's space.
    public const string AimMarker = "Aim";
    public const string RightShoulderMarker = "RightShoulder";
    public const string LeftShoulderMarker = "LeftShoulder";
    public const string RightElbowMarker = "RightElbow";
    public const string LeftElbowMarker = "LeftElbow";

    public const string HandPoseNode = "HandPose";
    public const string GripAnimation = "grip";
    public const string ThirdPersonGripAnimation = "third_person_grip";

    /// <summary>
    /// Other players' hold, in the character's space: the elbow nodes and <see cref="ChestNode"/>; in the editor also
    /// the character holding the gun.
    /// </summary>
    public const string ThirdPersonNode = "ThirdPerson";

    /// <summary>
    /// Under <see cref="ThirdPersonNode"/>: the anchor at the upper chest bone, the gun its child, the wrists the gun's.
    /// </summary>
    public const string ChestNode = "Chest";

    private const string CameraNode = "Camera";
    private const string CharacterNode = "Character";

    private static readonly WeaponHold?[] Templates = new WeaponHold?[(int)WeaponCatalog.LastId + 1];

    private Node3D _gun = null!;
    private Node3D _rightHand = null!;
    private Node3D? _leftHand;
    private Node3D _eye = null!;
    private AnimationPlayer? _handPose;

    // Editor previews.
    private ViewmodelArms? _arms;
    private Camera3D? _camera;
    private Node3D? _backdrop;
    private bool _lookApplied;
    private WeaponId _id;

    /// <summary>The grip the first-person preview shows; read again only when it changes.</summary>
    private Animation? _shownGrip;
    private bool _gripChanged = true;

    private bool _previewsBuilt;
    private Skeleton3D? _thirdPersonSkeleton;
    private int _thirdPersonHand = -1;

    /// <summary>
    /// The first-person view drawn as in the game, for the preview camera; see <see cref="ViewmodelPreview"/>.
    /// </summary>
    [Export]
    public bool GameLook { get; set; }

    /// <summary>With <see cref="GameLook"/>: the world's field of view, as the settings set it.</summary>
    [Export(PropertyHint.Range)]
    public float WorldFov { get; set; } = ViewmodelPreview.DefaultWorldFov;

    /// <summary>The weapon's field of view, as the settings set it.</summary>
    [Export(PropertyHint.Range)]
    public float WeaponFov { get; set; } = ViewmodelPreview.DefaultWeaponFov;

    /// <summary>The gun's own scene, at the hold's origin.</summary>
    public Node3D Gun => _gun;

    /// <summary>The right wrist, as the hand bone, in the gun's space.</summary>
    public Node3D RightHand => _rightHand;

    /// <summary>The left wrist in the gun's space; null for a gun held in one hand.</summary>
    public Node3D? LeftHand => _leftHand;

    /// <summary>
    /// The eye at the hip, the shoulders and elbows its children; in the game, taken out to the view by
    /// <see cref="TakeEye"/>.
    /// </summary>
    public Node3D Eye => _eye;

    /// <summary>The gun at the hip in view space: the eye at the origin, looking -Z.</summary>
    public Transform3D Hip { get; private set; }

    /// <summary>How far ahead of the eye the rear sight sits scoped, in meters.</summary>
    public float SightDistance { get; private set; }

    /// <summary>The first-person fingers' grip; null leaves the clip's fingers.</summary>
    public Animation? Grip => Animation(GripAnimation);

    /// <summary>Other players' fingers' grip; null leaves the clip's fingers.</summary>
    public Animation? ThirdPersonGrip => Animation(ThirdPersonGripAnimation);

    /// <summary>Other players' gun from the upper chest bone, in the character's axes.</summary>
    public Transform3D ThirdPersonGun { get; private set; }

    /// <summary>Other players' right wrist, as the hand bone, in the gun's space.</summary>
    public Transform3D ThirdPersonRightHand { get; private set; }

    /// <summary>Other players' left wrist in the gun's space; null for a gun held in one hand.</summary>
    public Transform3D? ThirdPersonLeftHand { get; private set; }

    /// <summary>Where other players' elbows bend toward, in the character's space.</summary>
    public Vector3 ThirdPersonRightElbow { get; private set; }

    public Vector3 ThirdPersonLeftElbow { get; private set; }

    /// <summary>
    /// A new instance of <paramref name="id"/>'s hold, outside the tree, without the editor's parts; throws when the
    /// scene is missing or lacks a node the game needs.
    /// </summary>
    public static WeaponHold Instantiate(WeaponId id)
    {
        var path = ModelPaths.Hold(id);
        var scene = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null;
        if (scene?.Instantiate() is not WeaponHold hold)
        {
            throw new InvalidOperationException("No weapon hold at " + path);
        }

        hold.Find();
        hold.GetNode(ThirdPersonNode).Free();
        hold.GetNodeOrNull(FirstPersonNode + "/" + CameraNode)?.Free();
        ModelLoader.UseNearestFiltering(hold._gun);
        return hold;
    }

    /// <summary>
    /// <paramref name="id"/>'s hold to read from, never put in the tree: made the first time, kept.
    /// </summary>
    public static WeaponHold Template(WeaponId id) => Templates[(int)id] ??= Instantiate(id);

    /// <summary>
    /// Takes the eye out of the hold, to be put at the view's origin: the shoulders and elbows stay where the eye
    /// sees them while the gun moves.
    /// </summary>
    public Node3D TakeEye()
    {
        RemoveChild(_eye);
        _eye.Transform = Transform3D.Identity;
        return _eye;
    }

    /// <summary>The same place and turn with the scale taken out.</summary>
    public static Transform3D Unscaled(Transform3D transform) =>
        new(transform.Basis.Orthonormalized(), transform.Origin);

    public override void _ValidateProperty(Godot.Collections.Dictionary property) =>
        ViewmodelPreview.LimitFov(property);

    /// <summary>
    /// Editor only: builds both previews from what is saved. Run from <see cref="_Process"/> rather than
    /// <c>_Ready</c>: a rebuild of the C# code in the open editor drops this script's fields but keeps the nodes it
    /// added, so the previews are made again, the stale ones freed first.
    /// </summary>
    private void BuildPreviews()
    {
        _previewsBuilt = true;
        if (!Enum.TryParse(SceneFilePath.GetFile().GetBaseName(), out _id))
        {
            GD.PushWarning("A weapon hold is named as its weapon's id: " + SceneFilePath);
            return;
        }

        FreeUnsaved(this);
        Find();
        AddFirstPersonPreview();
        AddThirdPersonPreview();
    }

    /// <summary>Frees every node under <paramref name="root"/> the scene does not save: what a preview added.</summary>
    private static void FreeUnsaved(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            if (child.Owner == null)
            {
                // Out of the tree now, not at the frame's end: the new previews must not find the stale ones.
                root.RemoveChild(child);
                child.QueueFree();
            }
            else
            {
                FreeUnsaved(child);
            }
        }
    }

    /// <summary>Editor only: both views follow the nodes as they are dragged.</summary>
    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint())
        {
            return;
        }

        if (!_previewsBuilt)
        {
            BuildPreviews();
        }

        if (_arms == null)
        {
            return;
        }

        ShowGrip();
        // The frozen clip no longer touches the skeleton: without a change it would not pose, nor reach, again.
        if (_thirdPersonSkeleton != null && _thirdPersonHand >= 0)
        {
            _thirdPersonSkeleton.SetBonePoseRotation(
                _thirdPersonHand, _thirdPersonSkeleton.GetBonePoseRotation(_thirdPersonHand));
        }

        if (GameLook != _lookApplied)
        {
            _lookApplied = GameLook;
            ViewmodelPreview.Look(_arms, GameLook);
            ViewmodelPreview.Look(_gun, GameLook);
        }

        if (_backdrop != null)
        {
            _backdrop.Visible = GameLook;
        }

        if (_camera != null)
        {
            ViewmodelPreview.Aim(_camera, GameLook, WorldFov, WeaponFov);
        }
    }

    public override void _ExitTree() => WatchGrip(null);

    /// <summary>Editor only: the first-person fingers take the grip again once it was keyed or swapped.</summary>
    private void ShowGrip()
    {
        var grip = Grip;
        if (grip != _shownGrip)
        {
            WatchGrip(grip);
        }

        if (_gripChanged && _arms != null)
        {
            _gripChanged = false;
            _arms.Pose(grip);
        }
    }

    private void WatchGrip(Animation? grip)
    {
        // A rebuild of the C# code keeps the watched grip but drops the link: only an existing one is undone.
        var changed = Callable.From(MarkGripChanged);
        if (_shownGrip != null && _shownGrip.IsConnected(Resource.SignalName.Changed, changed))
        {
            _shownGrip.Disconnect(Resource.SignalName.Changed, changed);
        }

        _shownGrip = grip;
        if (grip != null)
        {
            grip.Connect(Resource.SignalName.Changed, changed);
        }

        _gripChanged = true;
    }

    private void MarkGripChanged() => _gripChanged = true;

    private Animation? Animation(StringName name) =>
        _handPose != null && _handPose.HasAnimation(name) ? _handPose.GetAnimation(name) : null;

    /// <summary>Reads the nodes the game needs; throws when one is missing.</summary>
    private void Find()
    {
        _gun = GetNode<Node3D>(GunNode);
        _rightHand = GetNode<Node3D>(RightHandMarker);
        _leftHand = GetNodeOrNull<Node3D>(LeftHandMarker);
        _eye = GetNode<Node3D>(FirstPersonNode);
        _handPose = GetNodeOrNull<AnimationPlayer>(HandPoseNode);
        Hip = Unscaled(_eye.Transform).AffineInverse();
        SightDistance = Mathf.Abs(_eye.GetNode<Node3D>(AimMarker).Position.Z);

        var side = GetNode<Node3D>(ThirdPersonNode);
        var gun = side.GetNode<Node3D>(ChestNode + "/" + GunNode);
        ThirdPersonGun = Unscaled(gun.Transform);
        ThirdPersonRightHand = Unscaled(gun.GetNode<Node3D>(RightHandMarker).Transform);
        ThirdPersonLeftHand = gun.GetNodeOrNull<Node3D>(LeftHandMarker) is { } left ? Unscaled(left.Transform) : null;
        ThirdPersonRightElbow = side.GetNode<Node3D>(RightElbowMarker).Position;
        ThirdPersonLeftElbow = side.GetNode<Node3D>(LeftElbowMarker).Position;
    }

    private void AddFirstPersonPreview()
    {
        _camera = _eye.GetNodeOrNull<Camera3D>(CameraNode);
        _arms = new ViewmodelArms { Body = BodyId.Male };
        _eye.AddChild(_arms);
        _arms.Hold(this, _eye);
        _arms.Paint(PlayerColors.At(0));
        _backdrop = ViewmodelPreview.Backdrop();
        _eye.AddChild(_backdrop);
    }

    /// <summary>
    /// The character frozen in the weapon type's idle clip, both arms reaching straight for the saved wrist and elbow
    /// nodes, so dragging the gun, a wrist or an elbow moves the arm. Its fingers are left to the Animation panel, so
    /// keying them shows what is keyed.
    /// </summary>
    private void AddThirdPersonPreview()
    {
        var side = GetNodeOrNull<Node3D>(ThirdPersonNode);
        var character = side?.GetNodeOrNull<Node3D>(CharacterNode);
        var skeleton = character != null ? ModelLoader.FindSkeleton(character) : null;
        if (side == null || character == null || skeleton == null)
        {
            return;
        }

        // A rebuild of the C# code leaves this saved skeleton connected to the old preview's dead delegates.
        foreach (var connection in skeleton.GetSignalConnectionList(Skeleton3D.SignalName.SkeletonUpdated))
        {
            skeleton.Disconnect(Skeleton3D.SignalName.SkeletonUpdated, (Callable)connection["callable"]);
        }

        ModelLoader.PaintBody(character, PlayerColors.At(0));
        if (ModelLoader.AddAnimations(character) is { } animations
            && animations.HasAnimation(Weapon.Of(_id).Type.IdleClip))
        {
            ModelLoader.FreezeAtStart(animations, Weapon.Of(_id).Type.IdleClip);
        }

        var chest = side.GetNode<Node3D>(ChestNode);
        skeleton.AddChild(new ChestAnchor { Anchor = chest });
        var gun = chest.GetNode<Node3D>(GunNode);
        ArmRig.Right(skeleton).Aim(gun.GetNode<Node3D>(RightHandMarker), side.GetNode<Node3D>(RightElbowMarker));
        var left = ArmRig.Left(skeleton);
        if (gun.GetNodeOrNull<Node3D>(LeftHandMarker) is { } leftHand)
        {
            left.Aim(leftHand, side.GetNode<Node3D>(LeftElbowMarker));
        }
        else
        {
            left.Active = false;
        }

        _thirdPersonSkeleton = skeleton;
        _thirdPersonHand = skeleton.FindBone(ModelPaths.HandBone);
    }
}
