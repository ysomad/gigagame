using Game.Assets;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// How one gun sits in first person: its child of the viewmodel scene (<see cref="ModelPaths.ViewmodelScene"/>),
/// named as its id, every place in it a node dragged in the editor. The gun at the origin (<see cref="GunNode"/>) and
/// on it the wrists (<see cref="RightHandMarker"/>, <see cref="LeftHandMarker"/> on a gun held in both hands); the
/// eye around it at the hip (<see cref="FirstPersonNode"/>) with, in the eye's space, the scoped sight distance, both
/// shoulders and where the elbows bend toward. The fingers' grip is keyed on the worldmodel's character into the gun's
/// grip library (<see cref="ModelPaths.Grip"/>, <see cref="GripAnimation"/>). Other players see the gun as its
/// <see cref="WorldmodelSetup"/> places it. Only data: the scene's root (<see cref="ViewmodelPreview"/>) draws the
/// picked gun in the editor, through the code the game draws it with; the game takes an instance
/// (<see cref="Instantiate"/>).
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

    private static readonly ViewmodelSetup?[] Templates = new ViewmodelSetup?[(int)WeaponCatalog.LastId + 1];

    private Node3D _gun = null!;
    private Node3D _rightHand = null!;
    private Node3D? _leftHand;
    private Node3D _eye = null!;
    private WeaponId _id;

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
        setup.Read(id);
        ModelLoader.UseNearestFiltering(setup._gun);
        return setup;
    }

    /// <summary>
    /// Reads the nodes as <paramref name="id"/>'s viewmodel, as they are now; throws when one the game needs is
    /// missing. The editor's preview reads them again after they were dragged.
    /// </summary>
    public void Read(WeaponId id)
    {
        _id = id;
        _gun = GetNode<Node3D>(GunNode);
        _rightHand = GetNode<Node3D>(RightHandMarker);
        _leftHand = GetNodeOrNull<Node3D>(LeftHandMarker);
        _eye = GetNode<Node3D>(FirstPersonNode);
        Hip = Unscaled(_eye.Transform).AffineInverse();
        SightDistance = Mathf.Abs(_eye.GetNode<Node3D>(AimMarker).Position.Z);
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
}
