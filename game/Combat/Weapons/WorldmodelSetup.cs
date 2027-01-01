using System;

using Game.Assets;
using Game.Characters;
using Game.Players;
using Game.Simulation;
using Game.Simulation.Poses;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// How other players hold one gun: its child of the worldmodel scene (<see cref="ModelPaths.WorldmodelScene"/>,
/// <see cref="WeaponPicker"/>), named as its id, in the character's space, facing -Z, every place in it a node dragged
/// in the editor. The gun on an anchor kept at the
/// upper chest bone, facing as the character does (<see cref="ChestNode"/>, <see cref="ChestAnchor"/>), its wrists on
/// it, and where the elbows bend toward. The scene's character (<see cref="CharacterNode"/>, shared by every gun) is
/// the editor's alone: both
/// views' finger grips are keyed on it in the skeleton editor, into the gun's grip library played by
/// <see cref="HandPoseNode"/> (<see cref="ViewmodelSetup.GripOf"/>).
/// In the editor it draws the character through the code the game draws it with, in the clip and phase and body
/// picked in the inspector; what it adds is never saved. The game reads a template (<see cref="Template"/>) and holds
/// the gun with <see cref="WeaponInHand"/>.
/// </summary>
[Tool]
public partial class WorldmodelSetup : Node3D
{
    /// <summary>The anchor at the upper chest bone; the gun its child, the wrists the gun's.</summary>
    public const string ChestNode = "Chest";

    public const string HandPoseNode = "HandPose";

    private const string CharacterNode = "Character";

    private static readonly WorldmodelSetup?[] Templates = new WorldmodelSetup?[(int)WeaponCatalog.LastId + 1];

    private WeaponId _id;

    // Editor preview.
    private bool _previewBuilt;
    private BodyId _builtBody;
    private Skeleton3D? _skeleton;
    private AnimationPlayer? _animations;
    private HandPoseModifier? _fingers;
    private Animation? _shownGrip;
    private bool _gripChanged = true;
    private PoseClip _shownClip;
    private float _shownPhase = -1f;
    private float _playedPhase;
    private int _handBone = -1;

    /// <summary>Editor only: the clip the preview character plays.</summary>
    [Export]
    public PoseClip Clip { get; set; }

    /// <summary>Editor only: how far through <see cref="Clip"/>, 0 its first frame, 1 its last.</summary>
    [Export(PropertyHint.Range, "0,1,0.001")]
    public float Phase { get; set; }

    /// <summary>Editor only: <see cref="Clip"/> plays in a loop instead of holding <see cref="Phase"/>.</summary>
    [Export]
    public bool Playing { get; set; }

    /// <summary>
    /// Editor only: the keyed grip on the fingers. Off while keying them, so the skeleton editor shows the bones as
    /// they are being turned.
    /// </summary>
    [Export]
    public bool ShowGrip { get; set; } = true;

    /// <summary>
    /// Editor only: whose body holds the gun. Fingers are keyed on the male body, the saved character; the female one
    /// is drawn for a look.
    /// </summary>
    [Export]
    public BodyId Body { get; set; }

    /// <summary>The gun from the upper chest bone, in the character's axes.</summary>
    public Transform3D Gun { get; private set; }

    /// <summary>The right wrist, as the hand bone, in the gun's space.</summary>
    public Transform3D RightHand { get; private set; }

    /// <summary>The left wrist in the gun's space; null for a gun held in one hand.</summary>
    public Transform3D? LeftHand { get; private set; }

    /// <summary>Where the elbows bend toward, in the character's space.</summary>
    public Vector3 RightElbow { get; private set; }

    public Vector3 LeftElbow { get; private set; }

    /// <summary>The fingers' grip; null leaves the clip's fingers.</summary>
    public Animation? Grip => ViewmodelSetup.GripOf(_id, ViewmodelSetup.WorldmodelGripAnimation);

    /// <summary>
    /// <paramref name="id"/>'s worldmodel to read from, never put in the tree, without the character: made the first
    /// time, kept. Throws when the scene is missing or lacks a node the game needs.
    /// </summary>
    public static WorldmodelSetup Template(WeaponId id) => Templates[(int)id] ??= Instantiate(id);

    private static WorldmodelSetup Instantiate(WeaponId id)
    {
        var setup = WeaponPicker.Take<WorldmodelSetup>(ModelPaths.WorldmodelScene, id);
        setup._id = id;
        setup.Find();
        return setup;
    }

    /// <summary>Editor only: the character follows the inspector and the nodes as they are dragged.</summary>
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

        if (!_previewBuilt || Body != _builtBody)
        {
            BuildPreview();
        }

        if (_skeleton == null)
        {
            return;
        }

        Pose((float)delta);
        UpdateFingers();
        // The frozen clip no longer touches the skeleton: without a change it would not pose, nor reach, again.
        if (_handBone >= 0)
        {
            _skeleton.SetBonePoseRotation(_handBone, _skeleton.GetBonePoseRotation(_handBone));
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
        _skeleton = null;
        _fingers = null;
        _animations = null;
        WatchGrip(null);
        ModelLoader.FreeUnsaved(this);
    }

    /// <summary>
    /// Editor only: builds the preview from what is saved, again when the body changes; what an earlier preview of
    /// any gun added to the shared character is freed first. Run from
    /// <see cref="_Process"/> rather than <c>_Ready</c>: a rebuild of the C# code in the open editor drops this
    /// script's fields but keeps the nodes it added, so the preview is made again, the stale one freed first.
    /// </summary>
    private void BuildPreview()
    {
        _previewBuilt = true;
        _builtBody = Body;
        _skeleton = null;
        _shownPhase = -1f;
        if (!Enum.TryParse(Name.ToString(), out _id))
        {
            GD.PushWarning("A worldmodel is named as its weapon's id: " + Name);
            return;
        }

        ModelLoader.FreeUnsaved(this);
        Find();
        var saved = GetParent()?.GetNodeOrNull<Node3D>(CharacterNode);
        if (saved == null)
        {
            return;
        }

        ModelLoader.FreeUnsaved(saved);
        if (ModelLoader.FindSkeleton(saved) is { } savedSkeleton)
        {
            // A rebuild of the C# code leaves this saved skeleton connected to the old preview's dead delegates.
            foreach (var connection in savedSkeleton.GetSignalConnectionList(Skeleton3D.SignalName.SkeletonUpdated))
            {
                savedSkeleton.Disconnect(Skeleton3D.SignalName.SkeletonUpdated, (Callable)connection["callable"]);
            }
        }

        var character = Body == BodyId.Male ? saved : AddBody(saved);
        saved.Visible = character == saved;
        _skeleton = character != null ? ModelLoader.FindSkeleton(character) : null;
        if (character == null || _skeleton == null)
        {
            _skeleton = null;
            return;
        }

        ModelLoader.PaintBody(character, PlayerColors.At(0));
        _animations = ModelLoader.AddAnimations(character);
        _handBone = _skeleton.FindBone(ModelPaths.HandBone);
        HoldOwn(_skeleton);
    }

    /// <summary>The other body, unsaved, where the saved one stands.</summary>
    private Node3D? AddBody(Node3D saved)
    {
        var model = ModelLoader.TryLoad(ModelPaths.Character(Body));
        if (model == null)
        {
            return null;
        }

        model.Transform = saved.Transform;
        AddChild(model);
        return model;
    }

    /// <summary>
    /// Both arms reaching straight for the saved wrist and elbow nodes, so dragging the gun, a wrist or an elbow moves
    /// the arm; the fingers in the keyed grip.
    /// </summary>
    private void HoldOwn(Skeleton3D skeleton)
    {
        var chest = GetNode<Node3D>(ChestNode);
        skeleton.AddChild(new ChestAnchor { Anchor = chest });
        var gun = chest.GetNode<Node3D>(ViewmodelSetup.GunNode);
        ArmRig.Right(skeleton).Aim(
            gun.GetNode<Node3D>(ViewmodelSetup.RightHandMarker), GetNode<Node3D>(ViewmodelSetup.RightElbowMarker));
        var left = ArmRig.Left(skeleton);
        if (gun.GetNodeOrNull<Node3D>(ViewmodelSetup.LeftHandMarker) is { } leftHand)
        {
            left.Aim(leftHand, GetNode<Node3D>(ViewmodelSetup.LeftElbowMarker));
        }
        else
        {
            left.Active = false;
        }

        _fingers = new HandPoseModifier();
        skeleton.AddChild(_fingers);
        _gripChanged = true;
    }

    /// <summary>Editor only: the clip at the phase picked, or played on; posed again only when it changes.</summary>
    private void Pose(float delta)
    {
        if (_animations == null)
        {
            return;
        }

        var clip = CharacterModel.ClipName(Clip);
        if (!_animations.HasAnimation(clip))
        {
            clip = CharacterModel.ClipName(PoseClip.Idle);
            if (!_animations.HasAnimation(clip))
            {
                return;
            }
        }

        var length = (float)_animations.GetAnimation(clip).Length;
        if (Playing && length > 0f)
        {
            _playedPhase = Mathf.PosMod(_playedPhase + delta / length, 1f);
        }
        else
        {
            _playedPhase = Phase;
        }

        if (Clip != _shownClip || !Mathf.IsEqualApprox(_playedPhase, _shownPhase))
        {
            _shownClip = Clip;
            _shownPhase = _playedPhase;
            ModelLoader.FreezeAt(_animations, clip, _playedPhase);
        }
    }

    /// <summary>Editor only: the fingers take the grip again once it was keyed, swapped or switched.</summary>
    private void UpdateFingers()
    {
        if (_fingers == null)
        {
            return;
        }

        var grip = ShowGrip ? Grip : null;
        if (grip != _shownGrip)
        {
            WatchGrip(grip);
        }

        if (_gripChanged)
        {
            _gripChanged = false;
            _fingers.Use(grip);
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
        var gun = GetNode<Node3D>(ChestNode + "/" + ViewmodelSetup.GunNode);
        Gun = ViewmodelSetup.Unscaled(gun.Transform);
        RightHand = ViewmodelSetup.Unscaled(gun.GetNode<Node3D>(ViewmodelSetup.RightHandMarker).Transform);
        LeftHand = gun.GetNodeOrNull<Node3D>(ViewmodelSetup.LeftHandMarker) is { } left
            ? ViewmodelSetup.Unscaled(left.Transform)
            : null;
        RightElbow = GetNode<Node3D>(ViewmodelSetup.RightElbowMarker).Position;
        LeftElbow = GetNode<Node3D>(ViewmodelSetup.LeftElbowMarker).Position;
    }
}
