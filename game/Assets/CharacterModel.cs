using Game.Combat;
using Game.Movement;
using Game.Simulation;

using Godot;

namespace Game.Assets;

/// <summary>
/// A player's character with its clips and the held pistol, a separate model that follows the hand
/// bone. Feet at the origin, facing -Z. Drawn at the size the file has: never scaled in code. A model far
/// from the hull's size is warned about at load, and is fixed in the file or its import settings. Its body
/// takes the pose the simulation gives (<see cref="PlayerPose"/>), the one the hitboxes have: two clips at
/// their phases, blended, through an <see cref="AnimationTree"/> that only seeks.
/// </summary>
public partial class CharacterModel : Node3D
{
    private static readonly StringName SeekClip = "parameters/seek_clip/seek_request";
    private static readonly StringName SeekFrom = "parameters/seek_from/seek_request";
    private static readonly StringName BlendAmount = "parameters/blend/blend_amount";

    private readonly Color _color;
    private readonly BodyId _body;
    private readonly CharacterView _view;
    private Node3D? _weapon;
    private Transform3D _weaponHold;
    private int _hand = -1;
    private int _hips = -1;
    private AnimationTree? _tree;
    private AnimationNodeAnimation? _clip;
    private AnimationNodeAnimation? _from;
    private PlayerPose _lastPose;

    /// <summary><paramref name="color"/> colors the body material, telling players apart.</summary>
    public CharacterModel(Color color, BodyId body, CharacterView view = CharacterView.Other)
    {
        _color = color;
        _body = body;
        _view = view;
    }

    /// <summary>False when the character is not imported; the caller draws a stand-in.</summary>
    public bool IsLoaded { get; private set; }

    public Skeleton3D? Skeleton { get; private set; }

    /// <summary>The hips in the current pose: from the model's origin along the ground, in world space.</summary>
    public Vector3 HipsOffset
    {
        get
        {
            if (Skeleton == null || _hips < 0)
            {
                return Vector3.Zero;
            }

            var offset = Skeleton.GlobalTransform * Skeleton.GetBoneGlobalPose(_hips).Origin - GlobalPosition;
            return offset with { Y = 0f };
        }
    }

    /// <summary>Where shots leave the pistol, in world space.</summary>
    public Vector3 Muzzle => _weapon != null ? _weapon.GlobalTransform * Weapon.Held.Muzzle : GlobalPosition;

    public override void _Ready()
    {
        var path = ModelPaths.Character(_body);
        var model = ModelLoader.TryLoad(path);
        if (model == null)
        {
            return;
        }

        IsLoaded = true;
        ModelLoader.WarnIfSizeOff(path, ModelLoader.Bounds(model).Size.Y, MovementSettings.HullHeight);
        ModelLoader.PaintBody(model, _color);
        AddChild(ModelLoader.Turned(model, new Vector3(0f, Mathf.Pi, 0f)));
        Skeleton = ModelLoader.FindSkeleton(model);
        AddTree(model);
        if (Skeleton == null)
        {
            return;
        }

        _hips = Skeleton.FindBone(ModelPaths.HipsBone);

        if (_view == CharacterView.OwnBody)
        {
            CutHeadAndArms(model, Skeleton);
            ModelLoader.SetShadowCasting(this, GeometryInstance3D.ShadowCastingSetting.Off);
            return;
        }

        AddPistol(Skeleton);
        if (_view == CharacterView.OwnShadow)
        {
            ModelLoader.SetShadowCasting(this, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);
        }
    }

    /// <summary>
    /// Drops the neck and shoulders and everything they carry (head, arms; the viewmodel draws the arm): the
    /// torso stays, so looking down at a wide field of view shows a body, not legs cut off at the waist.
    /// </summary>
    private static void CutHeadAndArms(Node model, Skeleton3D skeleton)
    {
        var dropped = MeshCut.BoneWithChildren(skeleton, skeleton.FindBone(ModelPaths.NeckBone));
        dropped.UnionWith(MeshCut.BoneWithChildren(skeleton, skeleton.FindBone(ModelPaths.LeftShoulderBone)));
        dropped.UnionWith(MeshCut.BoneWithChildren(skeleton, skeleton.FindBone(ModelPaths.RightShoulderBone)));
        MeshCut.Keep(model, skeleton, dropped, keepInside: false);
    }

    /// <summary>The file clip a <see cref="PoseClip"/> plays; the held weapon's type gives the weapon clips.</summary>
    public static StringName ClipName(PoseClip clip)
    {
        var type = Weapon.Held.Type;
        return clip switch
        {
            PoseClip.Aim => type.AimClip,
            PoseClip.Reload => type.ReloadClip,
            PoseClip.Run => ModelPaths.RunClip,
            PoseClip.Sprint => ModelPaths.SprintClip,
            PoseClip.JumpStart => ModelPaths.JumpStartClip,
            PoseClip.Jump => ModelPaths.JumpClip,
            PoseClip.JumpLand => ModelPaths.JumpLandClip,
            PoseClip.CrouchIdle => ModelPaths.CrouchIdleClip,
            PoseClip.CrouchMove => ModelPaths.CrouchMoveClip,
            PoseClip.SlideStart => ModelPaths.SlideStartClip,
            PoseClip.Slide => ModelPaths.SlideClip,
            PoseClip.SlideExit => ModelPaths.SlideExitClip,
            PoseClip.Death => ModelPaths.DeathClip,
            PoseClip.GetUp => ModelPaths.GetUpClip,
            _ => type.IdleClip,
        };
    }

    /// <summary>Poses the body as <paramref name="pose"/> says: the clip at its phase, blended from the last.</summary>
    public void ShowPose(in PlayerPose pose)
    {
        if (_tree == null || _clip == null || _from == null)
        {
            return;
        }

        _clip.Animation = Playable(pose.Clip);
        _tree.Set(SeekClip, pose.PhaseFraction * Length(_clip.Animation));
        var blending = pose.BlendTicks > 0;
        _from.Animation = blending ? Playable(pose.FromClip) : _clip.Animation;
        _tree.Set(SeekFrom, (blending ? pose.FromPhaseFraction : pose.PhaseFraction) * Length(_from.Animation));
        _tree.Set(BlendAmount, blending ? pose.FromWeight : 0f);
        _tree.Advance(0);
    }

    /// <summary>
    /// True when a foot of the walking clip touched down between the last pose and <paramref name="pose"/>:
    /// call it once a frame, after <see cref="ShowPose"/>.
    /// </summary>
    public bool TookStep(in PlayerPose pose)
    {
        var last = _lastPose;
        _lastPose = pose;
        var stride = PoseBank.For(_body).Stride(pose.Clip);
        if (stride == null || last.Clip != pose.Clip || last.Phase == pose.Phase)
        {
            return false;
        }

        var forwards = (short)(pose.Phase - last.Phase) > 0;
        return stride.Crossed(last.PhaseFraction * stride.Length, pose.PhaseFraction * stride.Length, forwards);
    }

    /// <summary>
    /// Seeks only, in its own time: the pose comes from the simulation. Its root is the model, where the clips'
    /// %GeneralSkeleton tracks find the renamed skeleton.
    /// </summary>
    private void AddTree(Node3D model)
    {
        var library = ModelLoader.Animations();
        if (library == null)
        {
            return;
        }

        _clip = new AnimationNodeAnimation();
        _from = new AnimationNodeAnimation();
        var root = new AnimationNodeBlendTree();
        root.AddNode("clip", _clip);
        root.AddNode("seek_clip", new AnimationNodeTimeSeek());
        root.ConnectNode("seek_clip", 0, "clip");
        root.AddNode("from", _from);
        root.AddNode("seek_from", new AnimationNodeTimeSeek());
        root.ConnectNode("seek_from", 0, "from");
        root.AddNode("blend", new AnimationNodeBlend2());
        root.ConnectNode("blend", 0, "seek_clip");
        root.ConnectNode("blend", 1, "seek_from");
        root.ConnectNode("output", 0, "blend");
        _tree = new AnimationTree
        {
            TreeRoot = root,
            CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual,
        };
        _tree.AddAnimationLibrary(string.Empty, library);
        model.AddChild(_tree);
        _clip.Animation = Playable(PoseClip.Idle);
        _from.Animation = _clip.Animation;
    }

    private StringName Playable(PoseClip clip)
    {
        var name = ClipName(clip);
        return _tree!.HasAnimation(name) ? name : ClipName(PoseClip.Idle);
    }

    private float Length(StringName clip) => _tree!.HasAnimation(clip) ? (float)_tree.GetAnimation(clip).Length : 0f;

    /// <summary>
    /// The pistol follows the hand bone each time the skeleton poses, but is not its child: it keeps
    /// its real size whatever scale the character was imported at.
    /// </summary>
    private void AddPistol(Skeleton3D skeleton)
    {
        _hand = skeleton.FindBone(ModelPaths.HandBone);
        if (_hand < 0 || !WeaponHold.TryGet(Weapon.Held.Type, out _weaponHold))
        {
            GD.PushWarning("No hand bone or no weapon hold: " + Weapon.Held.Type.HoldScene);
            return;
        }

        _weapon = Held();
        skeleton.SkeletonUpdated += FollowHand;
    }

    private void FollowHand()
    {
        var hand = WeaponHold.Unscaled(Skeleton!.GlobalTransform * Skeleton.GetBoneGlobalPose(_hand));
        _weapon!.GlobalTransform = hand * _weaponHold;
    }

    private Node3D Held()
    {
        var holder = new Node3D { TopLevel = true };
        holder.AddChild(Weapon.Held.CreateModel());
        AddChild(holder);
        return holder;
    }
}
