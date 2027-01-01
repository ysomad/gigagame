using System;

using Game.Assets;
using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;
using Game.Simulation.Poses;

using Godot;

namespace Game.Characters;

/// <summary>
/// A player's character with its clips and the held weapon, a separate model that follows the hand
/// bone and changes with the weapon in the state. Feet at the origin, facing -Z. Drawn at the size the file
/// has: never scaled in code. A model far from the hull's size is warned about at load, and is fixed in the
/// file or its import settings. Its body takes the pose the simulation gives (<see cref="PlayerPose"/>), the
/// one the hitboxes have: two clips at their phases, blended, through an <see cref="AnimationTree"/> that only
/// seeks. Every gun is held as its own player sees it in first person, both hands on it (<see cref="WeaponInHand"/>).
/// </summary>
public partial class CharacterModel : Node3D
{
    private static readonly StringName SeekClip = "parameters/seek_clip/seek_request";
    private static readonly StringName SeekFrom = "parameters/seek_from/seek_request";
    private static readonly StringName BlendAmount = "parameters/blend/blend_amount";

    private Color _color;
    private Node3D? _model;
    private readonly BodyId _body;
    private readonly CharacterView _view;
    private WeaponInHand? _inHand;
    private WeaponId _weaponId = WeaponCatalog.Loadout;
    private bool _weaponShown = true;

    /// <summary>The weapon is drawn unless it blew up (<see cref="ShowWeapon"/>) or an emote hides it.</summary>
    private bool _weaponWanted = true;

    /// <summary>An emote shows more than what it blends with: the hands leave the gun, which is hidden.</summary>
    private bool _emoting;
    private int _hips = -1;
    private AnimationTree? _tree;
    private AnimationNodeAnimation? _clip;
    private AnimationNodeAnimation? _from;
    private PlayerPose _lastPose;

    /// <summary>The next pose is another player's: no step between it and the last one drawn.</summary>
    private bool _forgetPose;

    /// <summary>Per <see cref="PoseClip"/>: the clip played (idle when missing) and its length, found once.</summary>
    private readonly StringName[] _playable = new StringName[ClipCount];
    private readonly float[] _lengths = new float[ClipCount];
    private PoseClip _shownClip;
    private PoseClip _shownFrom;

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

    /// <summary>Where shots leave the held weapon, in world space.</summary>
    public Vector3 Muzzle =>
        HeldWeapon != null ? HeldWeapon.GlobalTransform * Weapon.Of(_weaponId).Muzzle : GlobalPosition;

    /// <summary>The held weapon's model as drawn, or null without a hand to hold it.</summary>
    public Node3D? HeldWeapon => _inHand?.Model;

    /// <summary>How far, in meters, the hands were drawn last from where the hold puts them: for checks.</summary>
    public float GripError => _inHand?.GripError ?? 0f;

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
        _model = model;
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
            CutToLegs(model, Skeleton);
            ModelLoader.SetShadowCasting(this, GeometryInstance3D.ShadowCastingSetting.Off);
            return;
        }

        AddWeapon(Skeleton);
        if (_view == CharacterView.OwnShadow)
        {
            ModelLoader.SetShadowCasting(this, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);
        }
    }

    /// <summary>
    /// Drops the spine and everything it carries (torso, head, arms; the viewmodel draws the arm): only the
    /// hips and legs stay, so looking down shows legs and feet and nothing blocks the view.
    /// </summary>
    private static void CutToLegs(Node model, Skeleton3D skeleton)
    {
        var dropped = MeshCut.BoneWithChildren(skeleton, skeleton.FindBone(ModelPaths.SpineBone));
        MeshCut.Keep(model, skeleton, dropped, keepInside: false);
    }

    /// <summary>
    /// The file clip a <see cref="PoseClip"/> plays. Every weapon type plays the pistol's clips (the only ones in the
    /// library), so one pose bank serves them all.
    /// </summary>
    public static StringName ClipName(PoseClip clip) => ClipNames[(int)clip];

    private static readonly int ClipCount = Enum.GetValues<PoseClip>().Length;

    /// <summary>Made once: a <see cref="StringName"/> from a string each frame would be garbage each frame.</summary>
    private static readonly StringName[] ClipNames = MakeClipNames();

    private static StringName[] MakeClipNames()
    {
        var names = new StringName[ClipCount];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = ClipFile((PoseClip)i);
        }

        return names;
    }

    private static string ClipFile(PoseClip clip)
    {
        var type = WeaponType.Pistol;
        return clip switch
        {
            PoseClip.Aim => type.AimClip,
            PoseClip.Reload => type.ReloadClip,
            PoseClip.Run => ModelPaths.RunClip,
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
            PoseClip.Strike => ModelPaths.StrikeClip,
            PoseClip.TPose => ModelPaths.TPoseClip,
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

        if (pose.Clip != _shownClip)
        {
            _shownClip = pose.Clip;
            _clip.Animation = _playable[(int)pose.Clip];
        }

        _tree.Set(SeekClip, pose.PhaseFraction * _lengths[(int)pose.Clip]);
        var blending = pose.BlendTicks > 0;
        var from = blending ? pose.FromClip : pose.Clip;
        if (from != _shownFrom)
        {
            _shownFrom = from;
            _from.Animation = _playable[(int)from];
        }

        _tree.Set(SeekFrom, (blending ? pose.FromPhaseFraction : pose.PhaseFraction) * _lengths[(int)from]);
        _tree.Set(BlendAmount, blending ? pose.FromWeight : 0f);
        _tree.Advance(0);
        var emote = EmoteWeight(pose);
        _inHand?.Reach(1f - emote);
        _emoting = emote > 0.5f;
        ApplyWeaponShown(force: false);
    }

    /// <summary>How much of an emote <paramref name="pose"/> shows, 0 to 1, blends included.</summary>
    private static float EmoteWeight(in PlayerPose pose)
    {
        var fromWeight = pose.BlendTicks > 0 ? pose.FromWeight : 0f;
        var weight = Emotes.IsEmote(pose.Clip) ? 1f - fromWeight : 0f;
        return pose.BlendTicks > 0 && Emotes.IsEmote(pose.FromClip) ? weight + fromWeight : weight;
    }

    /// <summary>
    /// True when a foot of the walking clip touched down between the last pose and <paramref name="pose"/>:
    /// call it once a frame, after <see cref="ShowPose"/>.
    /// </summary>
    public bool TookStep(in PlayerPose pose)
    {
        if (_forgetPose)
        {
            _forgetPose = false;
            _lastPose = pose;
            return false;
        }

        var last = _lastPose;
        _lastPose = pose;
        var stride = PoseBank.Current.Stride(pose.Clip);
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
        for (var i = 0; i < ClipCount; i++)
        {
            var name = ClipName((PoseClip)i);
            _playable[i] = _tree.HasAnimation(name) ? name : ClipName(PoseClip.Idle);
            _lengths[i] = _tree.HasAnimation(_playable[i]) ? (float)_tree.GetAnimation(_playable[i]).Length : 0f;
        }

        _shownClip = PoseClip.Idle;
        _shownFrom = PoseClip.Idle;
        _clip.Animation = _playable[(int)PoseClip.Idle];
        _from.Animation = _clip.Animation;
    }

    /// <summary>
    /// Draws another player from now on, on the same body: painted <paramref name="color"/>, with no step taken
    /// from the last player's pose. Cheaper than a new character.
    /// </summary>
    public void Reuse(Color color)
    {
        _forgetPose = true;
        if (color != _color && _model != null)
        {
            _color = color;
            ModelLoader.PaintBody(_model, color);
        }
    }

    /// <summary>
    /// Holds <paramref name="weapon"/> from now on, drawn unless <paramref name="shown"/> is false (a gun that
    /// blew up). Cheap when nothing changed: call it each frame.
    /// </summary>
    public void ShowWeapon(WeaponId weapon, bool shown)
    {
        _weaponWanted = shown;
        if (_inHand == null)
        {
            _weaponId = weapon;
            return;
        }

        var changed = weapon != _weaponId;
        if (changed)
        {
            _weaponId = weapon;
            _inHand.Hold(weapon, WorldmodelSetup.Template(weapon));
        }

        ApplyWeaponShown(changed);
    }

    /// <summary>Shows or hides the held model when that changed, or always with <paramref name="force"/>.</summary>
    private void ApplyWeaponShown(bool force)
    {
        var shown = _weaponWanted && !_emoting;
        if ((force || shown != _weaponShown) && _inHand?.Model != null)
        {
            _inHand.Model.Visible = shown;
            _weaponShown = shown;
        }
    }

    private void AddWeapon(Skeleton3D skeleton)
    {
        if (skeleton.FindBone(ModelPaths.HandBone) < 0)
        {
            GD.PushWarning("No hand bone to hold a weapon: " + ModelPaths.Character(_body));
            return;
        }

        _inHand = new WeaponInHand(skeleton, this)
        {
            Shadow = _view == CharacterView.OwnShadow ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : null,
        };
        _inHand.Hold(_weaponId, WorldmodelSetup.Template(_weaponId));
        _inHand.Model?.Visible = _weaponShown;
    }
}
