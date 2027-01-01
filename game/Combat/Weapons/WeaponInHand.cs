using Game.Assets;
using Game.Characters;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// A character's gun as other players see it, placed by its worldmodel's nodes (<see cref="WorldmodelSetup"/>): the
/// gun on an anchor at the upper chest bone, facing as the character does (<see cref="ChestAnchor"/>), so it follows
/// the clip's crouch, slide and run yet points ahead; both arms reach for the worldmodel's
/// wrists, the elbows bending toward its elbow nodes (<see cref="ArmRig"/>), the fingers take its
/// grip (<see cref="HandPoseModifier"/>). Rides the skeleton's own modifier pass, so nothing lags a frame
/// behind. Drawn only: hitboxes keep the clip's arms.
/// </summary>
public sealed class WeaponInHand
{
    private readonly ChestAnchor _chest = new();
    private readonly Node3D _anchor = new() { Name = "Chest" };
    private readonly Node3D _gun = new() { Name = "Gun" };
    private readonly Marker3D _rightWrist = new() { Name = "RightWrist" };
    private readonly Marker3D _leftWrist = new() { Name = "LeftWrist" };
    private readonly Marker3D _rightElbow = new() { Name = "RightElbow" };
    private readonly Marker3D _leftElbow = new() { Name = "LeftElbow" };
    private readonly ArmRig _rightArm;
    private readonly ArmRig _leftArm;
    private readonly HandPoseModifier _fingers = new();
    private readonly Skeleton3D _skeleton;
    private readonly int _rightHandBone;
    private readonly int _leftHandBone;

    /// <summary>Each weapon's model, made the first time it is held and kept, hidden, when another is.</summary>
    private readonly Node3D?[] _models = new Node3D?[(int)WeaponCatalog.LastId + 1];

    /// <summary>Rigs <paramref name="skeleton"/>, under <paramref name="character"/>, which faces -Z.</summary>
    public WeaponInHand(Skeleton3D skeleton, Node3D character)
    {
        _skeleton = skeleton;
        _rightHandBone = skeleton.FindBone(ModelPaths.HandBone);
        _leftHandBone = skeleton.FindBone(ModelPaths.LeftHandBone);
        skeleton.AddChild(_fingers);
        character.AddChild(_anchor);
        _chest.Anchor = _anchor;
        skeleton.AddChild(_chest);
        _anchor.AddChild(_gun);
        _gun.AddChild(_rightWrist);
        _gun.AddChild(_leftWrist);
        character.AddChild(_rightElbow);
        character.AddChild(_leftElbow);
        _rightArm = ArmRig.Right(skeleton);
        _rightArm.Aim(_rightWrist, _rightElbow);
        _leftArm = ArmRig.Left(skeleton);
        _leftArm.Aim(_leftWrist, _leftElbow);
        _leftArm.Active = false;

        // Only the game and the checks read the error; a C# rebuild would leave the editor's link dead.
        if (!Engine.IsEditorHint())
        {
            skeleton.SkeletonUpdated += MeasureHands;
        }
    }

    /// <summary>How the models cast shadows when made; null leaves them as imported.</summary>
    public GeometryInstance3D.ShadowCastingSetting? Shadow { get; set; }

    /// <summary>The held gun's model; null before the first <see cref="Hold"/>.</summary>
    public Node3D? Model { get; private set; }

    /// <summary>How far, in meters, the hands were drawn last from the worldmodel's wrists: for checks.</summary>
    public float GripError { get; private set; }

    /// <summary>
    /// Holds <paramref name="id"/> as <paramref name="setup"/>'s nodes place the gun and the hands: when the gun
    /// changes.
    /// </summary>
    public void Hold(WeaponId id, WorldmodelSetup setup)
    {
        if (_models[(int)id] is not { } model)
        {
            model = Weapon.Of(id).CreateModel();
            _gun.AddChild(model);
            _models[(int)id] = model;
            if (Shadow is { } shadow)
            {
                ModelLoader.SetShadowCasting(model, shadow);
            }
        }

        if (Model != model)
        {
            if (Model != null)
            {
                model.Visible = Model.Visible;
                Model.Visible = false;
            }

            Model = model;
            _fingers.Use(setup.Grip);
        }

        _gun.Transform = setup.Gun;
        _rightWrist.Transform = setup.RightHand;
        _rightElbow.Position = setup.RightElbow;
        _leftElbow.Position = setup.LeftElbow;
        _leftArm.Active = setup.LeftHand != null;
        if (setup.LeftHand is { } left)
        {
            _leftWrist.Transform = left;
        }
    }

    /// <summary>
    /// How much the hands hold the gun, 0 to 1: at 0 the arms and fingers keep the clip's pose (an emote). Cheap
    /// when unchanged: call it each frame.
    /// </summary>
    public void Reach(float share)
    {
        if (share == _fingers.Influence)
        {
            return;
        }

        _rightArm.Influence = share;
        _leftArm.Influence = share;
        _fingers.Influence = share;
    }

    /// <summary>Read as the skeleton updates, the only time the reached pose can be read.</summary>
    private void MeasureHands()
    {
        if (!_skeleton.IsInsideTree() || _rightHandBone < 0 || _leftHandBone < 0)
        {
            return;
        }

        var error = Distance(_rightHandBone, _rightWrist);
        GripError = _leftArm.Active ? Mathf.Max(error, Distance(_leftHandBone, _leftWrist)) : error;
    }

    private float Distance(int bone, Node3D wrist) =>
        (_skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(bone).Origin).DistanceTo(wrist.GlobalPosition);
}
