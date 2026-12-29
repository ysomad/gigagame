using Game.Client.FirstPerson;
using Game.Combat.Weapons;

using System;

using Godot;

namespace Game.Assets.Holds;

/// <summary>
/// One gun's hold bench, a scene per gun named as its <see cref="WeaponId"/> (<see cref="ModelPaths.Hold"/>): the gun
/// at the origin and, placed by eye, the hands on it (<see cref="WeaponHold.RightHandMarker"/>,
/// <see cref="WeaponHold.LeftHandMarker"/>), shared by the first-person arms and other players; the eye around it at
/// the hip (<see cref="WeaponHold.FirstPersonNode"/>, with the scoped distance and a preview camera); beside it the
/// character as other players see it, holding a copy of the gun the way the game does: in the hand, or a long gun
/// carried on the chest (<see cref="WeaponHold.CarryNode"/>), both hands on it; the fingers of each hand bend as the
/// root's finger sliders say. In the editor it draws both views live
/// from the nodes as they are dragged, the first-person arms from the shoulders <see cref="Viewmodel"/>'s scene
/// gives every gun; the game reads the saved scene through <see cref="WeaponHold"/>. What it adds is never saved.
/// </summary>
[Tool]
public partial class HoldBench : Node3D
{
    private const string GunNode = "Gun";
    private const string CameraNode = "Camera";
    private const string CharacterNode = "Character";
    private const double BodyRereadSeconds = 1.0;

    private readonly ViewmodelArm _rightArm = new();
    private readonly ViewmodelArm _leftArm = new() { Side = ArmSide.Left };
    private readonly ArmReach _rightReach = new()
    {
        RestBody = false, Pole = CharacterModel.RightElbowPole, PoleWeight = CharacterModel.ElbowPoleWeight,
    };

    private readonly ArmReach _leftReach = new()
    {
        RestBody = false, Pole = CharacterModel.LeftElbowPole, PoleWeight = CharacterModel.ElbowPoleWeight,
    };

    private readonly FingerCurl _rightFingers = new();
    private readonly FingerCurl _leftFingers = new();

    private bool _ready;
    private Weapon _weapon = Weapon.Loadout;
    private WeaponHold? _hold;
    private ViewmodelBody _body;
    private double _sinceReread;
    private bool _lookApplied;
    private Node3D? _gun;
    private Node3D? _firstPerson;
    private Camera3D? _camera;
    private Node3D? _backdrop;
    private Skeleton3D? _skeleton;
    private int _handBone = -1;
    private int _chestBone = -1;
    private Node3D? _chest;
    private Node3D? _sideGun;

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

    // How each finger bends beyond the clip's pose, -1 open to 1 closed; the thumb also swings across the palm.
    [ExportGroup("Right fingers")]
    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float RightThumb { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float RightThumbSpread { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float RightIndex { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float RightMiddle { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float RightRing { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float RightLittle { get; set; }

    [ExportGroup("Left fingers")]
    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float LeftThumb { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float LeftThumbSpread { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float LeftIndex { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float LeftMiddle { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float LeftRing { get; set; }

    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float LeftLittle { get; set; }

    public override void _ValidateProperty(Godot.Collections.Dictionary property) =>
        ViewmodelPreview.LimitFov(property);

    public override void _Ready()
    {
        if (!Engine.IsEditorHint())
        {
            return;
        }

        if (!Enum.TryParse<WeaponId>(SceneFilePath.GetFile().GetBaseName(), out var id))
        {
            GD.PushWarning("A hold bench is named as its weapon's id: " + SceneFilePath);
            return;
        }

        _weapon = Weapon.Of(id);
        _gun = GetNodeOrNull<Node3D>(GunNode);
        _body = Viewmodel.SavedBody(fresh: false);
        AddFirstPerson();
        AddSide();
        _ready = true;
    }

    public override void _ExitTree()
    {
        if (_skeleton != null)
        {
            _skeleton.SkeletonUpdated -= Follow;
        }
    }

    /// <summary>Both views from the nodes as they are now.</summary>
    public override void _Process(double delta)
    {
        if (!_ready)
        {
            return;
        }

        _hold = WeaponHold.From(this);
        _sinceReread += delta;
        if (_sinceReread >= BodyRereadSeconds)
        {
            _sinceReread = 0.0;
            _body = Viewmodel.SavedBody(fresh: true);
        }

        ShowFirstPerson(_hold);
        ShowSide(_hold);
        ModelLoader.HideBones(_skeleton);
    }

    private void AddFirstPerson()
    {
        _firstPerson = GetNodeOrNull<Node3D>(WeaponHold.FirstPersonNode);
        if (_firstPerson == null)
        {
            return;
        }

        _camera = _firstPerson.GetNodeOrNull<Camera3D>(CameraNode);
        _rightArm.FingerClip = _weapon.Type.IdleClip;
        _leftArm.FingerClip = _weapon.Type.IdleClip;
        _firstPerson.AddChild(_rightArm);
        _firstPerson.AddChild(_leftArm);
        _rightArm.Paint(PlayerColors.At(0));
        _leftArm.Paint(PlayerColors.At(0));
        _backdrop = ViewmodelPreview.Backdrop();
        _firstPerson.AddChild(_backdrop);
    }

    /// <summary>The arms on the gun as the viewmodel puts them, the gun where the eye sees it at the hip.</summary>
    private void ShowFirstPerson(WeaponHold hold)
    {
        if (_firstPerson == null)
        {
            return;
        }

        _rightArm.Fingers = hold.RightFingers;
        _leftArm.Fingers = hold.LeftFingers;
        _rightArm.Reach(hold.Hip * hold.RightHand, _body.Shoulder, _body.Pole);
        _leftArm.Visible = hold.LeftHand != null;
        if (hold.LeftHand is { } left)
        {
            _leftArm.Reach(hold.Hip * left, _body.LeftShoulder, _body.LeftPole);
        }

        if (GameLook != _lookApplied)
        {
            _lookApplied = GameLook;
            ViewmodelPreview.Look(_rightArm, GameLook);
            ViewmodelPreview.Look(_leftArm, GameLook);
            if (_gun != null)
            {
                ViewmodelPreview.Look(_gun, GameLook);
            }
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

    /// <summary>
    /// The character in the weapon type's idle clip, a copy of the gun in its hand and, on a long gun, both arms
    /// reaching for it on the chest, as <see cref="CharacterModel"/> draws other players.
    /// </summary>
    private void AddSide()
    {
        var side = GetNodeOrNull<Node3D>(WeaponHold.SideNode);
        var character = side?.GetNodeOrNull<Node3D>(CharacterNode);
        _skeleton = character != null ? ModelLoader.FindSkeleton(character) : null;
        if (side == null || character == null || _skeleton == null)
        {
            return;
        }

        _handBone = _skeleton.FindBone(ModelPaths.HandBone);
        _chestBone = _skeleton.FindBone(ModelPaths.UpperChestBone);
        _chest = side.GetNodeOrNull<Node3D>(WeaponHold.ChestNode);
        ModelLoader.PaintBody(character, PlayerColors.At(0));
        var animations = ModelLoader.AddAnimations(character);
        var clip = _weapon.Type.IdleClip;
        if (animations != null && animations.HasAnimation(clip))
        {
            ModelLoader.FreezeAtStart(animations, clip);
        }

        AddReach(side, _rightReach, ArmSide.Right);
        AddReach(side, _leftReach, ArmSide.Left);
        if (_rightFingers.Bind(_skeleton, ArmSide.Right) && _leftFingers.Bind(_skeleton, ArmSide.Left))
        {
            _skeleton.AddChild(_rightFingers);
            _skeleton.AddChild(_leftFingers);
        }

        _sideGun = new Node3D { TopLevel = true };
        _sideGun.AddChild(_weapon.CreateModel());
        side.AddChild(_sideGun);
        _skeleton.SkeletonUpdated += Follow;
    }

    private void AddReach(Node3D side, ArmReach reach, ArmSide arm)
    {
        reach.Space = side;
        reach.Active = false;
        if (_skeleton != null && reach.Bind(_skeleton, arm))
        {
            reach.Anchor(_skeleton, ModelPaths.UpperChestBone);
            _skeleton.AddChild(reach);
        }
    }

    private void ShowSide(WeaponHold hold)
    {
        if (_skeleton == null)
        {
            return;
        }

        var carried = hold.Carry != null && _weapon.Stock != null && hold.LeftHand != null;
        _rightReach.Active = carried;
        _leftReach.Active = carried;
        _rightFingers.Curl = hold.RightFingers;
        _leftFingers.Curl = carried ? hold.LeftFingers : default;
        if (carried)
        {
            var onChest = hold.Carry!.Value * new Transform3D(Basis.Identity, -_weapon.Stock!.Value);
            _rightReach.Target = onChest * hold.RightHand;
            _leftReach.Target = onChest * hold.LeftHand!.Value;
        }

        // The frozen clip no longer touches the skeleton: without a change it would not pose, nor reach, again.
        _skeleton.SetBonePoseRotation(_handBone, _skeleton.GetBonePoseRotation(_handBone));
    }

    /// <summary>
    /// After the skeleton posed and the arms reached: the chest node on its bone, the gun in the hand.
    /// </summary>
    private void Follow()
    {
        if (_skeleton == null || _hold == null || !IsInsideTree())
        {
            return;
        }

        if (_chest != null && _chestBone >= 0)
        {
            _chest.GlobalTransform =
                WeaponHold.Unscaled(_skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_chestBone));
        }

        if (_sideGun != null && _handBone >= 0)
        {
            var hand = WeaponHold.Unscaled(_skeleton.GlobalTransform * _skeleton.GetBoneGlobalPose(_handBone));
            _sideGun.GlobalTransform = hand * _hold.HandGrip;
        }
    }
}
