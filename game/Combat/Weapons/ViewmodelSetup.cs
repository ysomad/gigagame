using Game.Assets;
using Game.Characters;
using Game.Players;
using Game.Simulation;

using System;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// How one gun sits in first person: its child of the viewmodel scene (<see cref="ModelPaths.ViewmodelScene"/>,
/// <see cref="WeaponPicker"/>), named as its id, every place in it a node dragged in the editor. The gun at the origin (<see cref="GunNode"/>) and on it the wrists
/// (<see cref="RightHandMarker"/>, <see cref="LeftHandMarker"/> on a gun held in both hands); the eye around it at the
/// hip (<see cref="FirstPersonNode"/>) with, in the eye's space, the scoped sight distance, both shoulders and where
/// the elbows bend toward. The fingers' grip is keyed on the worldmodel's character into the gun's grip library
/// (<see cref="ModelPaths.Grip"/>, <see cref="GripAnimation"/>). Other players see the gun as its
/// <see cref="WorldmodelSetup"/> places it.
/// In the editor it draws the view live, through the code the game draws it with; what it adds is never saved.
/// The game takes an instance without the editor's parts (<see cref="Instantiate"/>).
/// </summary>
[Tool]
public partial class ViewmodelSetup : Node3D
{
    public const string GunNode = "Gun";
    public const string RightHandMarker = "RightHand";
    public const string LeftHandMarker = "LeftHand";
    public const string FirstPersonNode = "FirstPerson";

    // Under FirstPerson, in the eye's space; the elbows also in the worldmodel, in the character's space.
    public const string AimMarker = "Aim";
    public const string RightShoulderMarker = "RightShoulder";
    public const string LeftShoulderMarker = "LeftShoulder";
    public const string RightElbowMarker = "RightElbow";
    public const string LeftElbowMarker = "LeftElbow";

    /// <summary>The grip library's animations: first person's and other players'.</summary>
    public const string GripAnimation = "grip";

    public const string WorldmodelGripAnimation = "third_person_grip";

    private const string CameraNode = "Camera";

    private static readonly ViewmodelSetup?[] Templates = new ViewmodelSetup?[(int)WeaponCatalog.LastId + 1];

    private Node3D _gun = null!;
    private Node3D _rightHand = null!;
    private Node3D? _leftHand;
    private Node3D _eye = null!;
    private WeaponId _id;

    // Editor previews.
    private ViewmodelArms? _arms;
    private Camera3D? _camera;
    private Node3D? _backdrop;
    private bool _lookApplied;
    private bool _previewBuilt;

    /// <summary>The grip the preview shows; read again only when it changes.</summary>
    private Animation? _shownGrip;
    private bool _gripChanged = true;

    /// <summary>The view drawn as in the game, for the preview camera; see <see cref="ViewmodelPreview"/>.</summary>
    [Export]
    public bool GameLook { get; set; }

    /// <summary>With <see cref="GameLook"/>: the world's field of view, as the settings set it.</summary>
    [Export(PropertyHint.Range)]
    public float WorldFov { get; set; } = ViewmodelPreview.DefaultWorldFov;

    /// <summary>The weapon's field of view, as the settings set it.</summary>
    [Export(PropertyHint.Range)]
    public float WeaponFov { get; set; } = ViewmodelPreview.DefaultWeaponFov;

    /// <summary>The gun's own scene, at the origin.</summary>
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

    /// <summary>The fingers' grip; null leaves the clip's fingers.</summary>
    public Animation? Grip => GripOf(_id, GripAnimation);

    /// <summary>
    /// A new instance of <paramref name="id"/>'s viewmodel, outside the tree, without the editor's parts; throws when
    /// the scene is missing or lacks a node the game needs.
    /// </summary>
    public static ViewmodelSetup Instantiate(WeaponId id)
    {
        var setup = WeaponPicker.Take<ViewmodelSetup>(ModelPaths.ViewmodelScene, id);
        setup._id = id;
        setup.Find();
        setup.GetNodeOrNull(FirstPersonNode + "/" + CameraNode)?.Free();
        ModelLoader.UseNearestFiltering(setup._gun);
        return setup;
    }

    /// <summary>
    /// <paramref name="id"/>'s viewmodel to read from, never put in the tree: made the first time, kept.
    /// </summary>
    public static ViewmodelSetup Template(WeaponId id) => Templates[(int)id] ??= Instantiate(id);

    /// <summary>The animation <paramref name="name"/> of <paramref name="id"/>'s grip library, or null.</summary>
    public static Animation? GripOf(WeaponId id, StringName name)
    {
        var path = ModelPaths.Grip(id);
        var library = ResourceLoader.Exists(path) ? GD.Load<AnimationLibrary>(path) : null;
        return library != null && library.HasAnimation(name) ? library.GetAnimation(name) : null;
    }

    /// <summary>
    /// Takes the eye out of the viewmodel, to be put at the view's origin: the shoulders and elbows stay where the eye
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

    /// <summary>Editor only: the view follows the nodes as they are dragged.</summary>
    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint())
        {
            return;
        }

        // Only the gun picked in the scene draws a preview.
        if (!IsVisibleInTree())
        {
            DropPreview();
            return;
        }

        if (!_previewBuilt)
        {
            BuildPreview();
        }

        if (_arms == null)
        {
            return;
        }

        ShowGrip();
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

    private void DropPreview()
    {
        if (!_previewBuilt)
        {
            return;
        }

        _previewBuilt = false;
        WatchGrip(null);
        ModelLoader.FreeUnsaved(this);
        _arms = null;
        _camera = null;
        _backdrop = null;
        _lookApplied = false;
    }

    /// <summary>
    /// Editor only: builds the preview from what is saved. Run from <see cref="_Process"/> rather than <c>_Ready</c>:
    /// a rebuild of the C# code in the open editor drops this script's fields but keeps the nodes it added, so the
    /// preview is made again, the stale one freed first.
    /// </summary>
    private void BuildPreview()
    {
        _previewBuilt = true;
        if (!Enum.TryParse(Name.ToString(), out _id))
        {
            GD.PushWarning("A viewmodel is named as its weapon's id: " + Name);
            return;
        }

        ModelLoader.FreeUnsaved(this);
        Find();
        _camera = _eye.GetNodeOrNull<Camera3D>(CameraNode);
        _arms = new ViewmodelArms { Body = BodyId.Male };
        _eye.AddChild(_arms);
        _arms.Hold(this, _eye);
        _arms.Paint(PlayerColors.At(0));
        _backdrop = ViewmodelPreview.Backdrop();
        _eye.AddChild(_backdrop);
    }

    /// <summary>Editor only: the fingers take the grip again once it was keyed or swapped.</summary>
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
        // By name, not a delegate: a rebuild of the C# code in the open editor keeps it.
        var changed = new Callable(this, MethodName.MarkGripChanged);
        if (_shownGrip != null && _shownGrip.IsConnected(Resource.SignalName.Changed, changed))
        {
            _shownGrip.Disconnect(Resource.SignalName.Changed, changed);
        }

        _shownGrip = grip;
        grip?.Connect(Resource.SignalName.Changed, changed);
        _gripChanged = true;
    }

    private void MarkGripChanged() => _gripChanged = true;

    /// <summary>Reads the nodes the game needs; throws when one is missing.</summary>
    private void Find()
    {
        _gun = GetNode<Node3D>(GunNode);
        _rightHand = GetNode<Node3D>(RightHandMarker);
        _leftHand = GetNodeOrNull<Node3D>(LeftHandMarker);
        _eye = GetNode<Node3D>(FirstPersonNode);
        Hip = Unscaled(_eye.Transform).AffineInverse();
        SightDistance = Mathf.Abs(_eye.GetNode<Node3D>(AimMarker).Position.Z);
    }
}
