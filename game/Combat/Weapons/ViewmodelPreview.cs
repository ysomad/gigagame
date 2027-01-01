using System.Collections.Generic;
using System.Globalization;

using Game.Assets;
using Game.Characters;
using Game.Players;
using Game.Settings;
using Game.Simulation;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// The root of the viewmodel scene (<see cref="ModelPaths.ViewmodelScene"/>): one <see cref="ViewmodelSetup"/> child
/// per gun, named as its <see cref="WeaponId"/>, and the preview camera (<see cref="CameraNode"/>). In the editor it
/// draws the picked <see cref="Weapon"/> in first person, held by the picked <see cref="Character"/>'s arms, through
/// the game's own code (<see cref="ViewmodelArms"/>, <see cref="ViewmodelPose"/>).
/// <see cref="ViewmodelAnimation.Hold"/> shows the saved nodes, to be dragged, the arms following live; any other
/// <see cref="Animation"/> hides them and plays a copy of them, made again whenever they change. Game look off: the
/// imported materials and the camera at the weapon's field of view, as the game draws the gun; on: the game's shader
/// and both fields of view, with a floor and boxes standing in for the world, so through the camera the frame is the
/// game's. What it adds is never saved; the game takes the child it needs (<see cref="WeaponPicker.Take{T}"/>) and
/// never runs this.
/// </summary>
[Tool]
public partial class ViewmodelPreview : Node3D
{
    /// <summary>
    /// The preview camera, a saved child, so the editor can look through it; kept at the picked gun's eye.
    /// </summary>
    public const string CameraNode = "Camera";

    private const float EyeHeight = 1.6f;
    private static readonly Color BackdropColor = new(0.6f, 0.62f, 0.65f);

    private static readonly StringName WorldFovName = PropertyName.WorldFov;
    private static readonly StringName WeaponFovName = PropertyName.WeaponFov;

    private readonly List<Transform3D> _savedPlaces = [];
    private readonly List<Transform3D> _placesNow = [];

    private bool _built;
    private BodyId _builtCharacter;
    private Node3D? _view;
    private Node3D? _rig;
    private ViewmodelArms? _arms;
    private Node3D? _backdrop;

    /// <summary>
    /// The copy an animation plays, its eye taken out to the view; null in <see cref="ViewmodelAnimation.Hold"/>.
    /// </summary>
    private ViewmodelSetup? _copy;
    private Node3D? _copyEye;
    private WeaponId _copiedWeapon;
    private Vector3 _leftHandRest;

    /// <summary>The viewmodel the arms hold now: the saved one or the copy.</summary>
    private ViewmodelSetup? _held;
    private bool _lookApplied;
    private float _playedPhase;

    /// <summary>The grip the arms show; read again only when it changes.</summary>
    private Godot.Animation? _shownGrip;
    private bool _gripChanged = true;

    /// <summary>The gun shown.</summary>
    [Export]
    public WeaponId Weapon { get; set; }

    /// <summary>Whose arms hold it.</summary>
    [Export]
    public BodyId Character { get; set; }

    /// <summary>The motion played; <see cref="ViewmodelAnimation.Hold"/> to drag the nodes.</summary>
    [Export]
    public ViewmodelAnimation Animation { get; set; }

    /// <summary>How far through <see cref="Animation"/>, 0 its start, 1 its end.</summary>
    [Export(PropertyHint.Range, "0,1,0.001")]
    public float Phase { get; set; }

    /// <summary>
    /// <see cref="Animation"/> plays in a loop at the game's speed instead of holding <see cref="Phase"/>.
    /// </summary>
    [Export]
    public bool Playing { get; set; }

    /// <summary>The view drawn as in the game, through the preview camera.</summary>
    [Export]
    public bool GameLook { get; set; }

    /// <summary>With <see cref="GameLook"/>: the world's field of view, as the settings set it.</summary>
    [Export(PropertyHint.Range)]
    public float WorldFov { get; set; } = new GameSettings().Fov;

    /// <summary>The weapon's field of view, as the settings set it.</summary>
    [Export(PropertyHint.Range)]
    public float WeaponFov { get; set; } = new GraphicsSettings().ViewmodelFov;

    /// <summary>The field-of-view sliders go as far as the settings menu's.</summary>
    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        var name = property["name"].AsStringName();
        if (name == WorldFovName)
        {
            property["hint_string"] = Range(GameSettings.MinFov, GameSettings.MaxFov);
        }
        else if (name == WeaponFovName)
        {
            property["hint_string"] = Range(GraphicsSettings.MinViewmodelFov, GraphicsSettings.MaxViewmodelFov);
        }
    }

    /// <summary>Editor only: the view follows the inspector and the nodes as they are dragged.</summary>
    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint())
        {
            return;
        }

        if (!_built || Character != _builtCharacter)
        {
            Build();
        }

        if (GetNodeOrNull<ViewmodelSetup>(Weapon.ToString()) is not { } source || _view == null)
        {
            return;
        }

        source.Read(Weapon);
        ShowOnly(source, Animation == ViewmodelAnimation.Hold);
        _view.Transform = source.Transform * ViewmodelSetup.Unscaled(source.Eye.Transform);
        if (Animation == ViewmodelAnimation.Hold)
        {
            DropCopy();
            Hold(source, source.Eye);
        }
        else
        {
            Animate(source, (float)delta);
        }

        ShowGrip();
        ShowLook();
        if (GetNodeOrNull<Camera3D>(CameraNode) is { } camera)
        {
            camera.Transform = _view.Transform;
            Aim(camera);
        }

        _arms?.Follow();
    }

    /// <summary>The game's shader comes off before a save, so the scene keeps the imported materials.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationEditorPreSave && _lookApplied)
        {
            Look(false);
        }
    }

    public override void _ExitTree() => WatchGrip(null);

    /// <summary>
    /// Builds the preview: the view at the eye, the arms in it and the backdrop. Run from <see cref="_Process"/> rather
    /// than <c>_Ready</c>: a rebuild of the C# code in the open editor drops this script's fields but keeps the nodes
    /// it added, so the preview is made again, the stale one freed first.
    /// </summary>
    private void Build()
    {
        _built = true;
        _builtCharacter = Character;
        ModelLoader.FreeUnsaved(this);
        _copy = null;
        _copyEye = null;
        _held = null;
        _lookApplied = false;
        _view = new Node3D { Name = "View" };
        AddChild(_view);
        _rig = new Node3D { Name = "Rig" };
        _view.AddChild(_rig);
        _arms = new ViewmodelArms { Body = Character };
        _view.AddChild(_arms);
        _arms.Paint(PlayerColors.At(0));
        _backdrop = Backdrop();
        _view.AddChild(_backdrop);
    }

    /// <summary>Only the picked gun's saved nodes show, and only while they are being held still.</summary>
    private void ShowOnly(ViewmodelSetup source, bool shown)
    {
        foreach (var child in GetChildren())
        {
            if (child is ViewmodelSetup setup)
            {
                var visible = shown && setup == source;
                if (setup.Visible != visible)
                {
                    setup.Visible = visible;
                }
            }
        }
    }

    /// <summary>The arms on <paramref name="setup"/>, once each time it changes.</summary>
    private void Hold(ViewmodelSetup setup, Node3D eye)
    {
        if (_held != setup && _arms != null)
        {
            _held = setup;
            _arms.Hold(setup, eye);
            _gripChanged = true;
        }
    }

    /// <summary>
    /// <see cref="Animation"/> at its phase on a copy of <paramref name="source"/>, as the game moves it: made again
    /// when the gun or any of its nodes changed.
    /// </summary>
    private void Animate(ViewmodelSetup source, float delta)
    {
        Places(source, _placesNow);
        if (_copy == null || _copiedWeapon != Weapon || !Same(_placesNow, _savedPlaces))
        {
            Copy(source);
        }

        if (_copy == null || _rig == null)
        {
            return;
        }

        var weapon = Combat.Weapons.Weapon.Of(Weapon);
        var motion = ViewmodelMotion.Of(weapon.Type.Family);
        var stats = WeaponCatalog.Stats(Weapon);
        var phase = Phase;
        if (Playing)
        {
            var seconds = ViewmodelPose.Seconds(Animation, motion, stats);
            _playedPhase = Mathf.Wrap(_playedPhase + delta / seconds, 0f, 1f);
            phase = _playedPhase;
        }

        var moment = ViewmodelPose.Moment(Animation, phase, motion, stats);
        var scoped = ViewmodelPose.Scoped(
            weapon.RearSight, weapon.FrontSight, _copy.SightDistance, _copy.Gun.Transform);
        _copy.Transform = ViewmodelPose.Held(motion, _copy.Hip, scoped, moment);
        _copy.LeftHand?.Position = ViewmodelPose.LeftHand(motion, _leftHandRest, moment);

        _rig.Transform = ViewmodelPose.Rig(motion, _copy.SightDistance, moment);
    }

    /// <summary>
    /// A copy of the saved nodes as they are now, its eye at the view, as the game takes a viewmodel.
    /// </summary>
    private void Copy(ViewmodelSetup source)
    {
        DropCopy();
        _savedPlaces.Clear();
        _savedPlaces.AddRange(_placesNow);
        _copiedWeapon = Weapon;
        var copy = (ViewmodelSetup)source.Duplicate();
        copy.Visible = true;
        copy.Transform = Transform3D.Identity;
        _rig!.AddChild(copy);
        copy.Read(Weapon);
        _leftHandRest = copy.LeftHand?.Position ?? Vector3.Zero;
        _copyEye = copy.TakeEye();
        _view!.AddChild(_copyEye);
        _copy = copy;
        _lookApplied = false;
        Hold(copy, _copyEye);
    }

    private void DropCopy()
    {
        if (_copy == null)
        {
            return;
        }

        if (_held == _copy)
        {
            _held = null;
        }

        _copy.QueueFree();
        _copyEye?.QueueFree();
        _copy = null;
        _copyEye = null;
    }

    /// <summary>
    /// The place of every saved node under <paramref name="setup"/>, in order: what a copy is made from.
    /// </summary>
    private static void Places(ViewmodelSetup setup, List<Transform3D> places)
    {
        places.Clear();
        foreach (var node in setup.FindChildren("*", nameof(Node3D), true))
        {
            places.Add(((Node3D)node).Transform);
        }
    }

    private static bool Same(List<Transform3D> a, List<Transform3D> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (var i = 0; i < a.Count; i++)
        {
            if (!a[i].IsEqualApprox(b[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The fingers take the grip again once it was keyed or swapped.</summary>
    private void ShowGrip()
    {
        var grip = ViewmodelSetup.GripOf(Weapon, ViewmodelSetup.GripAnimation);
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

    private void WatchGrip(Godot.Animation? grip)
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

    private void ShowLook()
    {
        if (GameLook != _lookApplied)
        {
            Look(GameLook);
        }

        _backdrop?.Visible = GameLook;
    }

    /// <summary>The game's shader on the arms, every gun and the copy, or the imported materials.</summary>
    private void Look(bool gameLook)
    {
        _lookApplied = gameLook;
        foreach (var child in GetChildren())
        {
            if (child is ViewmodelSetup setup)
            {
                Look(setup, gameLook);
            }
        }

        if (_arms != null)
        {
            Look(_arms, gameLook);
        }

        if (_copy != null)
        {
            Look(_copy, gameLook);
        }
    }

    private static void Look(Node root, bool gameLook)
    {
        if (gameLook)
        {
            ViewmodelMaterial.Apply(root);
        }
        else
        {
            ViewmodelMaterial.Remove(root);
        }
    }

    /// <summary>
    /// The camera as the game's: the world's field of view across, or the weapon's up and down.
    /// </summary>
    private void Aim(Camera3D camera)
    {
        var keep = GameLook ? Camera3D.KeepAspectEnum.Width : Camera3D.KeepAspectEnum.Height;
        var fov = GameLook ? WorldFov : WeaponFov;
        if (camera.KeepAspect != keep || !Mathf.IsEqualApprox(camera.Fov, fov))
        {
            camera.KeepAspect = keep;
            camera.Fov = fov;
        }

        if (!Mathf.IsEqualApprox(ViewmodelMaterial.Fov, WeaponFov))
        {
            ViewmodelMaterial.SetFov(WeaponFov);
        }
    }

    /// <summary>A floor under the eye and a few boxes ahead, in view space, for the world's field of view.</summary>
    private static Node3D Backdrop()
    {
        var backdrop = new Node3D { Name = "Backdrop" };
        var material = new StandardMaterial3D { AlbedoColor = BackdropColor };
        backdrop.AddChild(Box(new Vector3(40f, 0.1f, 40f), new Vector3(0f, -EyeHeight - 0.05f, 0f), material));
        backdrop.AddChild(Box(Vector3.One, new Vector3(-2f, -EyeHeight + 0.5f, -6f), material));
        backdrop.AddChild(Box(new Vector3(1f, 2f, 1f), new Vector3(3f, -EyeHeight + 1f, -10f), material));
        backdrop.AddChild(Box(Vector3.One, new Vector3(0.5f, -EyeHeight + 0.5f, -16f), material));
        return backdrop;
    }

    private static MeshInstance3D Box(Vector3 size, Vector3 position, Material material) => new()
    {
        Mesh = new BoxMesh { Size = size },
        Position = position,
        MaterialOverride = material,
    };

    private static string Range(float min, float max) =>
        min.ToString(CultureInfo.InvariantCulture) + "," + max.ToString(CultureInfo.InvariantCulture) + ",1";
}
