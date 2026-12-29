using Game.Assets;
using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// The own pistol in first person, held by the own arm (<see cref="ViewmodelArm"/>), a child of the main
/// camera. Drawn in the main frame by <see cref="ViewmodelMaterial"/>: its own field of view, in front of
/// the world, with a soft fill light of its own in that shader that keeps it readable with the sun behind
/// the player. The pistol kicks on a shot, bobs with steps and lags behind the view; a reload dips it, tilted
/// to show its magazine well, then racks it on the way up. Timed from <see cref="WeaponSettings"/>.
/// The layout is placed by eye in its scene (<see cref="Scene"/>): markers for the shoulder, the elbow's
/// pole and the pistol at the hip and scoped, a camera to preview it in the editor, where it draws live;
/// <see cref="PreviewScope"/> and <see cref="PreviewReload"/> scrub those poses there.
/// </summary>
[Tool]
public partial class Viewmodel : Node3D
{
    public const string Scene = "res://Client/FirstPerson/Viewmodel.tscn";

    // Children of the scene, placed in the editor, in view space.
    private const string ShoulderMarker = "Shoulder";
    private const string PoleMarker = "ElbowPole";

    /// <summary>Under the held weapon type's group (named as the type): the weapon at the hip.</summary>
    private const string RestMarker = "Rest";

    /// <summary>
    /// Under the type's group: how far ahead of the eye the rear sight sits scoped (only its distance
    /// counts). The sights themselves go on the view axis, lined up, so they sit on the screen's center
    /// whatever the field of view; where they are on each weapon its scene says.
    /// </summary>
    private const string ScopedMarker = "Scoped";

    /// <summary>Only for previewing in the editor; removed in the game.</summary>
    private const string PreviewCamera = "PreviewCamera";

    /// <summary>What is left of bob, sway and kick with the sights up, so the aim stays steady.</summary>
    private const float ScopedMotion = 0.25f;

    private const float KickSeconds = 0.12f;
    private static readonly Vector3 KickOffset = new(0f, 0.02f, 0.06f);
    private const float KickPitch = 0.08f;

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
    private static readonly Vector3 ReloadDip = new(-0.05f, -0.1f, 0.05f);
    private static readonly Vector3 ReloadTilt = new(0.45f, 0.25f, 0.7f);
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
    private Node3D _rest = new();
    private Node3D _scoped = new();
    private readonly Node3D _rig = new();
    private readonly Node3D _weapon = Weapon.Held.CreateModel();
    private readonly ViewmodelArm _arm = new();
    private Color? _paintedColor;
    private float _kickLeft;
    private float _bobPhase;
    private float _bobWeight;
    private Vector2 _sway;
    private Vector2 _lastLook;

    /// <summary>The own body, whose arm holds the weapon; set before the viewmodel enters the tree.</summary>
    public BodyId Body
    {
        get => _arm.Body;
        set => _arm.Body = value;
    }

    /// <summary>
    /// Where shots leave the barrel, in world space, where this layer draws it; see
    /// <see cref="ViewmodelMaterial.SeenByMain"/> for where the world shows it.
    /// </summary>
    public Vector3 Muzzle => _weapon.GlobalTransform * Weapon.Held.Muzzle;

    /// <summary>Editor only: how far the sights are up in the preview, 0 to 1.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float PreviewScope { get; set; }

    /// <summary>Editor only: how far through a reload the preview is, 0 to 1.</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float PreviewReload { get; set; }

    public override void _Ready()
    {
        _shoulder = GetNode<Node3D>(ShoulderMarker);
        _pole = GetNode<Node3D>(PoleMarker);
        var group = GetNode(Weapon.Held.Type.Name);
        _rest = group.GetNode<Node3D>(RestMarker);
        _scoped = group.GetNode<Node3D>(ScopedMarker);
        if (!Engine.IsEditorHint())
        {
            GetNodeOrNull(PreviewCamera)?.QueueFree();
        }

        AddChild(_rig);
        _weapon.Transform = _rest.Transform;
        _rig.AddChild(_weapon);
        AddChild(_arm);
        ModelLoader.SetShadowCasting(this, GeometryInstance3D.ShadowCastingSetting.Off);
        ViewmodelMaterial.Apply(this);
    }

    /// <summary>
    /// Called each frame with the own drawn state, whether it stands on the ground, the view angles in
    /// radians, how far the sights are up, 0 to 1, and the own <see cref="PlayerColors"/> color.
    /// </summary>
    public void Show(
        in PlayerState own, long tick, bool onGround, Vector2 look, float scope, Color color, float delta)
    {
        Visible = own.IsAlive;
        PoseReload(PlayerCombat.ReloadProgress(own, tick), scope);
        Bob(own, onGround, delta);
        Sway(look, delta);
        var kick = _kickLeft > 0f ? Mathf.Ease(_kickLeft / KickSeconds, 2f) : 0f;
        _kickLeft -= delta;
        var bob = new Vector3(
            Mathf.Sin(_bobPhase) * BobSide, -Mathf.Abs(Mathf.Cos(_bobPhase)) * BobHeight, 0f) * _bobWeight;
        var motion = Mathf.Lerp(1f, ScopedMotion, scope);
        var offset = KickOffset.Lerp(ScopedKickOffset, scope) * kick + bob * motion;
        var pivot = new Vector3(0f, 0f, -SightDistance) * scope;
        var kickTurn = new Basis(Vector3.Right, KickPitch * kick * Mathf.Lerp(1f, ScopedKickPitch, scope));
        var sway = Basis.FromEuler(new Vector3(_sway.Y, _sway.X, 0f) * motion);
        _rig.Transform = new Transform3D(Basis.Identity, offset)
            * new Transform3D(kickTurn, pivot - kickTurn * pivot)
            * new Transform3D(sway, Vector3.Zero);
        Dress(color);
        HoldPistol();
    }

    /// <summary>In the editor: the pose the preview sliders ask for, still, in the first player's color.</summary>
    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint())
        {
            return;
        }

        PoseReload(PreviewReload, PreviewScope);
        _rig.Transform = Transform3D.Identity;
        Dress(PlayerColors.At(0));
        HoldPistol();
    }

    private void HoldPistol()
    {
        _arm.Place(_shoulder.Position, _pole.Position);
        _arm.Hold(_rig.Transform * _weapon.Transform);
    }

    /// <summary>The arm in the own player's color, as other players see their body.</summary>
    private void Dress(Color color)
    {
        if (color != _paintedColor)
        {
            _paintedColor = color;
            _arm.Paint(color);
            ViewmodelMaterial.Apply(_arm);
        }
    }

    public void Kick()
    {
        _kickLeft = KickSeconds;
    }

    /// <summary>
    /// The pistol's place for a reload <paramref name="progress"/> through, 0 to 1, from where it is held:
    /// at the hip or, <paramref name="scope"/> of the way, at the eye, as the markers place it.
    /// </summary>
    private void PoseReload(float progress, float scope)
    {
        var low = Mathf.SmoothStep(0f, DipInEnd, progress)
            * (1f - Mathf.SmoothStep(DipOutStart, DipOutEnd, progress));
        var bump = Pulse(progress, MagazineInStart, MagazineInEnd);
        var rack = Pulse(progress, RackStart, RackEnd);
        var held = _rest.Transform.InterpolateWith(ScopedPose(), scope);
        var offset = ReloadDip * low + new Vector3(0f, MagazineBump * bump, RackBack * rack);
        var tilt = Basis.FromEuler(ReloadTilt * low + new Vector3(RackPitch * rack, 0f, 0f));
        _weapon.Transform = new Transform3D(held.Basis * tilt, held.Origin + offset);
    }

    /// <summary>How far ahead of the eye the rear sight sits scoped, in meters.</summary>
    private float SightDistance => Mathf.Abs(_scoped.Position.Z);

    /// <summary>
    /// The weapon scoped: the line from its rear sight to its front sight on the view axis, pointing ahead,
    /// the rear sight <see cref="SightDistance"/> ahead of the eye.
    /// </summary>
    private Transform3D ScopedPose()
    {
        var weapon = Weapon.Held;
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
