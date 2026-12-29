using Game.Assets;
using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// The own weapon in first person, held by the own arm (<see cref="ViewmodelArm"/>), a child of the main
/// camera. Drawn in the main frame by <see cref="ViewmodelMaterial"/>: its own field of view, in front of
/// the world, with a soft fill light of its own in that shader that keeps it readable with the sun behind
/// the player. Each family moves its own way (<see cref="ViewmodelMotion"/>): it kicks on a shot, a shotgun is pumped
/// and a sniper rifle's bolt worked after it, it bobs with steps and lags behind the view, rises when drawn; a reload
/// dips it, tilted to show its magazine well, then racks it on the way up. Long guns are held in both hands, the
/// left on the gun's foregrip marker. Timed from the weapon's stats.
/// Its scene (<see cref="Scene"/>) holds what the body gives every gun, placed by eye: both shoulders and the elbows'
/// poles, and a camera to preview it in the editor, where it draws live (<see cref="ViewmodelPreview"/>);
/// <see cref="PreviewScope"/> and <see cref="PreviewReload"/> scrub the poses there. Each gun's own part, where the
/// eye sees it at the hip, scoped, and where the hands sit on it, is its hold bench (<see cref="WeaponHold"/>), reread
/// in the editor every second so a saved change shows.
/// </summary>
[Tool]
public partial class Viewmodel : Node3D
{
    public const string Scene = "res://Client/FirstPerson/Viewmodel.tscn";

    // Children of the scene, placed in the editor, in view space.
    private const string ShoulderMarker = "Shoulder";
    private const string PoleMarker = "ElbowPole";
    private const string LeftShoulderMarker = "LeftShoulder";
    private const string LeftPoleMarker = "LeftElbowPole";

    /// <summary>Only for previewing in the editor; removed in the game.</summary>
    private const string PreviewCamera = "PreviewCamera";

    private const double EditorRereadSeconds = 1.0;

    /// <summary>What is left of bob, sway and kick with the sights up, so the aim stays steady.</summary>
    private const float ScopedMotion = 0.25f;


    /// <summary>Scoped, the kick goes straight back along the view axis, so the sights stay centered.</summary>
    private static readonly Vector3 ScopedKickOffset = new(0f, 0f, 0.035f);

    /// <summary>Scoped, the muzzle rises this part of the hip kick, turning about the rear sight.</summary>
    private const float ScopedKickPitch = 0.6f;

    private const float BobHeight = 0.012f;
    private const float BobSide = 0.015f;

    /// <summary>
    /// Metres between steps the bob guesses between footsteps; each one sets it right (<see cref="Step"/>).
    /// </summary>
    private const float BobStepDistance = 2.4f;
    private const float SwayPerRadianPerSecond = 0.02f;
    private const float SwayLimit = 0.08f;
    private const float SettlePerSecond = 12f;

    // Reload, as parts of its time: dip in, hold low (the magazine goes in with a bump), rack, back up.
    // Only half the pistol leaves the view, so the reload stays readable.
    private const float DipInEnd = 0.2f;
    private const float MagazineInStart = 0.5f;
    private const float MagazineInEnd = 0.62f;
    private const float RackStart = 0.78f;
    private const float RackEnd = 0.9f;
    private const float DipOutStart = 0.75f;
    private const float DipOutEnd = 0.95f;
    private const float MagazineBump = 0.03f;
    private const float RackBack = 0.035f;
    private const float RackPitch = 0.15f;

    private Node3D _shoulder = new();
    private Node3D _pole = new();
    private Node3D _leftShoulder = new();
    private Node3D _leftPole = new();
    private WeaponHold _hold = WeaponHold.Of(WeaponCatalog.Loadout);
    private readonly Node3D _rig = new();
    private Node3D _weapon = Weapon.Loadout.CreateModel();

    /// <summary>Each weapon's model, made the first time it is held and kept, hidden, when another is.</summary>
    private readonly Node3D?[] _models = new Node3D?[(int)WeaponCatalog.LastId + 1];
    private WeaponId _weaponId = WeaponCatalog.Loadout;
    private readonly ViewmodelArm _arm = new();
    private readonly ViewmodelArm _leftArm = new() { Side = ArmSide.Left };
    private ViewmodelMotion _motion = ViewmodelMotion.Pistol;
    private float _cycleLeft;
    private float _cycleSeconds;
    private float _drawLeft;
    private float _drawSeconds;
    private Color? _paintedColor;
    private float _kickLeft;
    private float _bobPhase;
    private float _bobWeight;
    private Vector2 _sway;
    private Vector2 _lastLook;

    /// <summary>
    /// Drawn with the game's shader: always in the game, in the editor as <see cref="GameLook"/> says.
    /// </summary>
    private bool _lookApplied = true;
    private Camera3D? _previewCamera;
    private Node3D? _backdrop;
    private double _sinceReread;

    /// <summary>The own body, whose arm holds the weapon; set before the viewmodel enters the tree.</summary>
    public BodyId Body
    {
        get => _arm.Body;
        set
        {
            _arm.Body = value;
            _leftArm.Body = value;
        }
    }

    /// <summary>
    /// Where shots leave the barrel, in world space, where this layer draws it; see
    /// <see cref="ViewmodelMaterial.SeenByMain"/> for where the world shows it.
    /// </summary>
    public Vector3 Muzzle => _weapon.GlobalTransform * Weapon.Of(_weaponId).Muzzle;

    /// <summary>The held weapon's model as this layer draws it.</summary>
    public Node3D WeaponModel => _weapon;

    /// <summary>Editor only: the weapon the preview holds, to lay out each type's markers.</summary>
    [Export]
    public WeaponId PreviewWeapon { get; set; } = WeaponCatalog.Loadout;

    /// <summary>Editor only: how far the sights are up in the preview, 0 to 1.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float PreviewScope { get; set; }

    /// <summary>Editor only: how far through a reload the preview is, 0 to 1.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float PreviewReload { get; set; }

    /// <summary>
    /// Editor only: drawn as in the game, for the preview camera; see <see cref="ViewmodelPreview"/>.
    /// </summary>
    [Export]
    public bool GameLook { get; set; }

    /// <summary>Editor only, with <see cref="GameLook"/>: the world's field of view, as the settings set it.</summary>
    [Export(PropertyHint.Range)]
    public float WorldFov { get; set; } = ViewmodelPreview.DefaultWorldFov;

    /// <summary>Editor only: the weapon's field of view, as the settings set it.</summary>
    [Export(PropertyHint.Range)]
    public float WeaponFov { get; set; } = ViewmodelPreview.DefaultWeaponFov;

    /// <summary>
    /// The shoulders and elbow poles as saved in the scene, read without making it: for the hold benches.
    /// </summary>
    public static ViewmodelBody SavedBody(bool fresh)
    {
        var mode = fresh ? ResourceLoader.CacheMode.Replace : ResourceLoader.CacheMode.Reuse;
        var state = ResourceLoader.Load<PackedScene>(Scene, null, mode).GetState();
        var shoulder = ModelLoader.SavedTransform(state, ShoulderMarker)?.Origin ?? Vector3.Zero;
        var pole = ModelLoader.SavedTransform(state, PoleMarker)?.Origin ?? Vector3.Zero;
        return new ViewmodelBody(shoulder, pole,
            ModelLoader.SavedTransform(state, LeftShoulderMarker)?.Origin ?? shoulder,
            ModelLoader.SavedTransform(state, LeftPoleMarker)?.Origin ?? pole);
    }

    public override void _ValidateProperty(Godot.Collections.Dictionary property) =>
        ViewmodelPreview.LimitFov(property);

    public override void _Ready()
    {
        _shoulder = GetNode<Node3D>(ShoulderMarker);
        _pole = GetNode<Node3D>(PoleMarker);
        _leftShoulder = GetNodeOrNull<Node3D>(LeftShoulderMarker) ?? _shoulder;
        _leftPole = GetNodeOrNull<Node3D>(LeftPoleMarker) ?? _pole;
        ReadHold();
        if (Engine.IsEditorHint())
        {
            _previewCamera = GetNodeOrNull<Camera3D>(PreviewCamera);
            _lookApplied = GameLook;
        }
        else
        {
            GetNodeOrNull(PreviewCamera)?.QueueFree();
        }

        AddChild(_rig);
        _weapon.Transform = _hold.Hip;
        _rig.AddChild(_weapon);
        _models[(int)_weaponId] = _weapon;
        AddChild(_arm);
        AddChild(_leftArm);
        ModelLoader.SetShadowCasting(this, GeometryInstance3D.ShadowCastingSetting.Off);
        if (_lookApplied)
        {
            ViewmodelMaterial.Apply(this);
        }

        if (Engine.IsEditorHint())
        {
            _backdrop = ViewmodelPreview.Backdrop();
            AddChild(_backdrop);
        }
    }

    /// <summary>
    /// Called each frame with the own drawn state, whether it stands on the ground, the view angles in
    /// radians, how far the sights are up, 0 to 1, and the own <see cref="PlayerColors"/> color.
    /// </summary>
    public void Show(
        in PlayerState own, long tick, bool onGround, Vector2 look, float scope, Color color, float delta)
    {
        Visible = own.IsAlive;
        Hold(own.Weapon);
        PoseReload(PlayerCombat.ReloadProgress(own, tick), scope, CycleProgress(), DrawProgress());
        _cycleLeft -= delta;
        _drawLeft -= delta;
        Bob(own, onGround, delta);
        Sway(look, delta);
        var kick = _kickLeft > 0f ? Mathf.Ease(_kickLeft / _motion.KickSeconds, 2f) : 0f;
        _kickLeft -= delta;
        var bob = new Vector3(
            Mathf.Sin(_bobPhase) * BobSide, -Mathf.Abs(Mathf.Cos(_bobPhase)) * BobHeight, 0f) * _bobWeight;
        var motion = Mathf.Lerp(1f, ScopedMotion, scope);
        var offset = _motion.KickOffset.Lerp(ScopedKickOffset, scope) * kick + bob * motion;
        var pivot = new Vector3(0f, 0f, -SightDistance) * scope;
        var kickTurn = new Basis(Vector3.Right, _motion.KickPitch * kick * Mathf.Lerp(1f, ScopedKickPitch, scope));
        var sway = Basis.FromEuler(new Vector3(_sway.Y, _sway.X, 0f) * motion);
        _rig.Transform = new Transform3D(Basis.Identity, offset)
            * new Transform3D(kickTurn, pivot - kickTurn * pivot)
            * new Transform3D(sway, Vector3.Zero);
        Dress(color);
        HoldWeapon();
    }

    /// <summary>
    /// In the editor: the pose the preview sliders ask for, still, in the first player's color, drawn as
    /// <see cref="GameLook"/> asks; the gun's hold reread now and then.
    /// </summary>
    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint())
        {
            return;
        }

        Hold(PreviewWeapon);
        _sinceReread += delta;
        if (_sinceReread >= EditorRereadSeconds)
        {
            _sinceReread = 0.0;
            _hold = WeaponHold.Reread(_weaponId);
        }

        if (GameLook != _lookApplied)
        {
            _lookApplied = GameLook;
            ViewmodelPreview.Look(_rig, GameLook);
            ViewmodelPreview.Look(_arm, GameLook);
            ViewmodelPreview.Look(_leftArm, GameLook);
            _paintedColor = null;
        }

        if (_backdrop != null)
        {
            _backdrop.Visible = GameLook;
        }

        if (_previewCamera != null)
        {
            ViewmodelPreview.Aim(_previewCamera, GameLook, WorldFov, WeaponFov);
        }

        PoseReload(PreviewReload, PreviewScope, 0f, 0f);
        _rig.Transform = Transform3D.Identity;
        Dress(PlayerColors.At(0));
        HoldWeapon();
    }

    /// <summary>Swaps in <paramref name="weapon"/>'s model, hold and motion when it changes.</summary>
    private void Hold(WeaponId weapon)
    {
        if (weapon == _weaponId || !IsInsideTree())
        {
            return;
        }

        _weaponId = weapon;
        _weapon.Visible = false;
        if (_models[(int)weapon] is not { } model)
        {
            model = Weapon.Of(weapon).CreateModel();
            _rig.AddChild(model);
            ModelLoader.SetShadowCasting(model, GeometryInstance3D.ShadowCastingSetting.Off);
            if (_lookApplied)
            {
                ViewmodelMaterial.Apply(model);
            }

            _models[(int)weapon] = model;
        }

        model.Transform = _weapon.Transform;
        model.Visible = true;
        _weapon = model;
        ReadHold();
        _cycleLeft = 0f;
        _drawSeconds = SimulationRate.ToSeconds(WeaponCatalog.Stats(weapon).DrawTicks);
        _drawLeft = Engine.IsEditorHint() ? 0f : _drawSeconds;
    }

    /// <summary>The held gun's hold; the fingers take its type's clip, the motion its family's.</summary>
    private void ReadHold()
    {
        var type = Weapon.Of(_weaponId).Type;
        _hold = WeaponHold.Of(_weaponId);
        _arm.FingerClip = type.IdleClip;
        _leftArm.FingerClip = type.IdleClip;
        _motion = ViewmodelMotion.Of(type.Family);
    }

    /// <summary>
    /// The hands where the gun's hold places them: the right on the grip; on a long gun the left under the barrel,
    /// slid along the gun while it is worked.
    /// </summary>
    private void HoldWeapon()
    {
        var weapon = _rig.Transform * _weapon.Transform;
        _arm.Fingers = _hold.RightFingers;
        _leftArm.Fingers = _hold.LeftFingers;
        _arm.Reach(weapon * _hold.RightHand, _shoulder.Position, _pole.Position);
        _leftArm.Visible = _hold.LeftHand != null;
        if (_hold.LeftHand is not { } grip)
        {
            return;
        }

        var slide = _motion.LeftHandCycle * Pulse(CycleProgress(), _motion.CycleStart, _motion.CycleEnd);
        _leftArm.Reach(weapon * new Transform3D(grip.Basis, grip.Origin + slide), _leftShoulder.Position,
            _leftPole.Position);
    }

    /// <summary>The arm in the own player's color, as other players see their body.</summary>
    private void Dress(Color color)
    {
        if (color == _paintedColor)
        {
            return;
        }

        _paintedColor = color;
        _arm.Paint(color);
        _leftArm.Paint(color);
        if (_lookApplied)
        {
            ViewmodelMaterial.Apply(_arm);
            ViewmodelMaterial.Apply(_leftArm);
        }
    }

    /// <summary>How far, in meters, the hands are drawn from where the hold puts them: for checks.</summary>
    public float GripError() =>
        Mathf.Max(_arm.ReachError, _leftArm.Visible ? _leftArm.ReachError : 0f);

    /// <summary>
    /// A shot: the kick, then, for a weapon worked between shots, its cycle within the time to the next.
    /// </summary>
    public void Kick()
    {
        _kickLeft = _motion.KickSeconds;
        if (_motion.HasCycle)
        {
            _cycleSeconds = SimulationRate.ToSeconds(WeaponCatalog.Stats(_weaponId).ShotTicks);
            _cycleLeft = _cycleSeconds;
        }
    }

    /// <summary>0 to 1 through the time between shots after a shot; 0 when idle.</summary>
    private float CycleProgress() => _cycleLeft > 0f && _cycleSeconds > 0f ? 1f - _cycleLeft / _cycleSeconds : 0f;

    /// <summary>1 as the weapon is taken in hand, down to 0 once it is up.</summary>
    private float DrawProgress() => _drawLeft > 0f && _drawSeconds > 0f ? _drawLeft / _drawSeconds : 0f;

    /// <summary>
    /// The weapon's place for a reload <paramref name="progress"/> through, 0 to 1, from where it is held: at the hip
    /// or, <paramref name="scope"/> of the way, at the eye, as the markers place it; worked between shots
    /// <paramref name="cycle"/> of the way, and lowered <paramref name="draw"/> of the way while drawn.
    /// </summary>
    private void PoseReload(float progress, float scope, float cycle, float draw)
    {
        var low = Mathf.SmoothStep(0f, DipInEnd, progress)
            * (1f - Mathf.SmoothStep(DipOutStart, DipOutEnd, progress));
        var bump = Pulse(progress, MagazineInStart, MagazineInEnd);
        var rack = Pulse(progress, RackStart, RackEnd);
        var worked = Pulse(cycle, _motion.CycleStart, _motion.CycleEnd);
        var drawn = Mathf.Ease(draw, 2f);
        var hip = _hold.Hip;
        var held = hip.InterpolateWith(ScopedPose(), scope);
        var offset = _motion.ReloadDip * low + new Vector3(0f, MagazineBump * bump, RackBack * rack)
            + _motion.CycleOffset * worked + _motion.DrawDrop * drawn;
        var tilt = Basis.FromEuler(_motion.ReloadTilt * low + new Vector3(RackPitch * rack, 0f, 0f)
            + _motion.CycleTurn * worked + _motion.DrawTilt * drawn);
        _weapon.Transform = new Transform3D(held.Basis * tilt, held.Origin + offset);
    }

    /// <summary>How far ahead of the eye the rear sight sits scoped, in meters.</summary>
    private float SightDistance => _hold.SightDistance;

    /// <summary>
    /// The weapon scoped: the line from its rear sight to its front sight on the view axis, pointing ahead,
    /// the rear sight <see cref="SightDistance"/> ahead of the eye, so the sights sit on the screen's center whatever
    /// the field of view.
    /// </summary>
    private Transform3D ScopedPose()
    {
        var weapon = Weapon.Of(_weaponId);
        var back = (weapon.RearSight - weapon.FrontSight).Normalized();
        var right = Vector3.Up.Cross(back).Normalized();
        var sightLine = new Basis(right, back.Cross(right), back);
        var turn = sightLine.Transposed();
        return new Transform3D(turn, new Vector3(0f, 0f, -SightDistance) - turn * weapon.RearSight);
    }

    /// <summary>A bump from 0 up to 1 and back between <paramref name="start"/> and <paramref name="end"/>.</summary>
    private static float Pulse(float progress, float start, float end) =>
        progress > start && progress < end ? Mathf.Sin(Mathf.Pi * (progress - start) / (end - start)) : 0f;

    /// <summary>A dip each step and a sway every two, at the footstep rhythm, faded in and out.</summary>
    private void Bob(in PlayerState own, bool onGround, float delta)
    {
        var speed = PlayerMovement.HorizontalSpeed(own.Velocity);
        var walking = onGround && own.Stance != Stance.Sliding;
        var weight = walking ? Mathf.Clamp(speed / MovementSettings.WalkSpeed, 0f, 1f) : 0f;
        _bobWeight = Mathf.Lerp(_bobWeight, weight, Settle(delta));
        _bobPhase = Mathf.Wrap(_bobPhase + speed * delta * Mathf.Pi / BobStepDistance, 0f, Mathf.Tau);
    }

    /// <summary>A foot touched down: the bob is at its lowest now, whatever its own rhythm drifted to.</summary>
    public void Step()
    {
        _bobPhase = Mathf.Wrap(Mathf.Round(_bobPhase / Mathf.Pi) * Mathf.Pi, 0f, Mathf.Tau);
    }

    /// <summary>The weapon trails the view: turning right swings it left a little, then it settles.</summary>
    private void Sway(Vector2 look, float delta)
    {
        var turn = new Vector2(Mathf.AngleDifference(_lastLook.Y, look.Y), look.X - _lastLook.X);
        _lastLook = look;
        var rate = delta > 0f ? turn / delta : Vector2.Zero;
        var target = (rate * SwayPerRadianPerSecond).Clamp(-SwayLimit, SwayLimit);
        _sway = _sway.Lerp(-target, Settle(delta));
    }

    private static float Settle(float delta) => 1f - Mathf.Exp(-SettlePerSecond * delta);
}
