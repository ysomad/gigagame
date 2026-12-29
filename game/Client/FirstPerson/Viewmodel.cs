using Game.Assets;
using Game.Assets.Holds;
using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// The own weapon in first person, a child of the main camera, the eye at its origin. Each gun comes as its hold
/// (<see cref="WeaponHold"/>): the gun where the eye sees it at the hip, the hands on it, the shoulders and elbows
/// where the eye sees them, all placed in the editor; the arms (<see cref="ViewmodelArms"/>) reach for those nodes, so
/// whatever moves the gun moves the hands with it. Drawn in the main frame by <see cref="ViewmodelMaterial"/>: its own
/// field of view, in front of the world. Each family moves its own way (<see cref="ViewmodelMotion"/>): it kicks on a
/// shot, a shotgun is pumped and a sniper rifle's bolt worked after it, it bobs with steps and lags behind the view,
/// rises when drawn; a reload dips it, tilted to show its magazine well, then racks it on the way up. Timed from the
/// weapon's stats.
/// </summary>
public partial class Viewmodel : Node3D
{
    /// <summary>What is left of bob, sway and kick with the sights up, so the aim stays steady.</summary>
    private const float ScopedMotion = 0.25f;

    /// <summary>Scoped, the kick goes straight back along the view axis, so the sights stay centered.</summary>
    private static readonly Vector3 ScopedKickOffset = new(0f, 0f, 0.035f);

    /// <summary>Scoped, the muzzle rises this part of the hip kick, turning about the rear sight.</summary>
    private const float ScopedKickPitch = 0.6f;

    // A strike bashes with the weapon, as parts of its time: drawn back and canted, thrust forward muzzle down, back.
    private const float StrikeWindUpEnd = 0.2f;
    private const float StrikeThrustEnd = 0.4f;
    private static readonly Vector3 StrikeWindUpOffset = new(0.02f, 0.015f, 0.05f);
    private static readonly Vector3 StrikeThrustOffset = new(-0.03f, -0.02f, -0.16f);
    private const float StrikeWindUpPitch = 0.2f;
    private const float StrikeThrustPitch = -0.3f;
    private const float StrikeWindUpRoll = 0.35f;
    private const float StrikeThrustRoll = 0.15f;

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

    private readonly Node3D _rig = new() { Name = "Rig" };
    private readonly ViewmodelArms _arms = new() { Name = "Arms" };

    /// <summary>Each gun's hold, made the first time it is held and kept, hidden, when another is.</summary>
    private readonly WeaponHold?[] _holds = new WeaponHold?[(int)WeaponCatalog.LastId + 1];

    private WeaponHold _hold = null!;
    private WeaponId _weaponId;

    /// <summary>The left wrist as the hold places it, before a pump slides it along the gun.</summary>
    private Vector3 _leftHandRest;

    private ViewmodelMotion _motion = ViewmodelMotion.Pistol;
    private float _cycleLeft;
    private float _cycleSeconds;
    private float _drawLeft;
    private float _drawSeconds;
    private Color? _paintedColor;
    private float _kickLeft;
    private float _strikeLeft;
    private float _strikeSeconds;
    private float _bobPhase;
    private float _bobWeight;
    private Vector2 _sway;
    private Vector2 _lastLook;

    /// <summary>The own body, whose arms hold the weapon; set before the viewmodel enters the tree.</summary>
    public BodyId Body
    {
        get => _arms.Body;
        set => _arms.Body = value;
    }

    /// <summary>
    /// Where shots leave the barrel, in world space, where this layer draws it; see
    /// <see cref="ViewmodelMaterial.SeenByMain"/> for where the world shows it.
    /// </summary>
    public Vector3 Muzzle => _hold.Gun.GlobalTransform * Weapon.Of(_weaponId).Muzzle;

    /// <summary>The held weapon's model as this layer draws it.</summary>
    public Node3D WeaponModel => _hold.Gun;

    /// <summary>How far, in meters, the hands are drawn from where the hold puts them: for checks.</summary>
    public float GripError => _arms.GripError;

    public override void _Ready()
    {
        AddChild(_rig);
        AddChild(_arms);
        ModelLoader.SetShadowCasting(_arms, GeometryInstance3D.ShadowCastingSetting.Off);

        // Releases show the gun alone until the hands hold thin guns without covering the sights.
        _arms.Visible = OS.IsDebugBuild();
        _weaponId = WeaponCatalog.Loadout;
        Take(_weaponId);
        _drawLeft = 0f;
    }

    /// <summary>
    /// Called each frame with the own drawn state, whether it stands on the ground, the view angles in
    /// radians, how far the sights are up, 0 to 1, and the own <see cref="PlayerColors"/> color.
    /// </summary>
    public void Show(
        in PlayerState own, long tick, bool onGround, Vector2 look, float scope, Color color, float delta)
    {
        Visible = own.IsAlive;
        if (own.Weapon != _weaponId)
        {
            Take(own.Weapon);
        }

        Pose(PlayerCombat.ReloadProgress(own, tick), scope);
        _cycleLeft -= delta;
        _drawLeft -= delta;
        Bob(own, onGround, delta);
        Sway(look, delta);
        var kick = _kickLeft > 0f ? Mathf.Ease(_kickLeft / _motion.KickSeconds, 2f) : 0f;
        _kickLeft -= delta;
        var bob = new Vector3(
            Mathf.Sin(_bobPhase) * BobSide, -Mathf.Abs(Mathf.Cos(_bobPhase)) * BobHeight, 0f) * _bobWeight;
        var motion = Mathf.Lerp(1f, ScopedMotion, scope);
        StrikePose(out var strikeOffset, out var strikePitch, out var strikeRoll);
        _strikeLeft -= delta;
        var offset = _motion.KickOffset.Lerp(ScopedKickOffset, scope) * kick + bob * motion + strikeOffset;
        var pivot = new Vector3(0f, 0f, -_hold.SightDistance) * scope;
        var kickPitch = _motion.KickPitch * kick * Mathf.Lerp(1f, ScopedKickPitch, scope) + strikePitch;
        var kickTurn = new Basis(Vector3.Right, kickPitch);
        var sway = Basis.FromEuler(new Vector3(_sway.Y, _sway.X, 0f) * motion + new Vector3(0f, 0f, strikeRoll));
        _rig.Transform = new Transform3D(Basis.Identity, offset)
            * new Transform3D(kickTurn, pivot - kickTurn * pivot)
            * new Transform3D(sway, Vector3.Zero);
        _arms.Follow();
        Dress(color);
    }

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

    /// <summary>A strike: the weapon bashes forward and comes back for as long as no shot can come.</summary>
    public void Strike()
    {
        _strikeSeconds = Mathf.Max(SimulationRate.ToSeconds(WeaponSettings.StrikeRecoveryTicks), 0.05f);
        _strikeLeft = _strikeSeconds;
    }

    /// <summary>Where the bash is now: wound up, thrust, then eased back to rest; nothing when not striking.</summary>
    private void StrikePose(out Vector3 offset, out float pitch, out float roll)
    {
        offset = Vector3.Zero;
        pitch = 0f;
        roll = 0f;
        if (_strikeLeft <= 0f)
        {
            return;
        }

        var progress = 1f - _strikeLeft / _strikeSeconds;
        if (progress < StrikeWindUpEnd)
        {
            var windUp = Mathf.SmoothStep(0f, 1f, progress / StrikeWindUpEnd);
            offset = StrikeWindUpOffset * windUp;
            pitch = StrikeWindUpPitch * windUp;
            roll = StrikeWindUpRoll * windUp;
            return;
        }

        var thrust = progress < StrikeThrustEnd
            ? Mathf.Ease((progress - StrikeWindUpEnd) / (StrikeThrustEnd - StrikeWindUpEnd), 0.4f)
            : 1f;
        var rest = progress < StrikeThrustEnd
            ? 1f
            : 1f - Mathf.SmoothStep(0f, 1f, (progress - StrikeThrustEnd) / (1f - StrikeThrustEnd));
        offset = StrikeWindUpOffset.Lerp(StrikeThrustOffset, thrust) * rest;
        pitch = Mathf.Lerp(StrikeWindUpPitch, StrikeThrustPitch, thrust) * rest;
        roll = Mathf.Lerp(StrikeWindUpRoll, StrikeThrustRoll, thrust) * rest;
    }

    /// <summary>A foot touched down: the bob is at its lowest now, whatever its own rhythm drifted to.</summary>
    public void Step()
    {
        _bobPhase = Mathf.Wrap(Mathf.Round(_bobPhase / Mathf.Pi) * Mathf.Pi, 0f, Mathf.Tau);
    }

    /// <summary>Takes <paramref name="weapon"/> in hand: its hold, made the first time, its eye at the view.</summary>
    private void Take(WeaponId weapon)
    {
        if (_hold != null)
        {
            _hold.Visible = false;
        }

        _weaponId = weapon;
        if (_holds[(int)weapon] is not { } hold)
        {
            hold = WeaponHold.Instantiate(weapon);
            _rig.AddChild(hold);
            AddChild(hold.TakeEye());
            ModelLoader.SetShadowCasting(hold, GeometryInstance3D.ShadowCastingSetting.Off);
            ViewmodelMaterial.Apply(hold);
            _holds[(int)weapon] = hold;
        }

        hold.Visible = true;
        _hold = hold;
        _leftHandRest = hold.LeftHand?.Position ?? Vector3.Zero;
        _arms.Hold(hold, hold.Eye);
        _motion = ViewmodelMotion.Of(Weapon.Of(weapon).Type.Family);
        _cycleLeft = 0f;
        _drawSeconds = SimulationRate.ToSeconds(WeaponCatalog.Stats(weapon).DrawTicks);
        _drawLeft = _drawSeconds;
    }

    /// <summary>The arms in the own player's color, as other players see their body.</summary>
    private void Dress(Color color)
    {
        if (color == _paintedColor)
        {
            return;
        }

        _paintedColor = color;
        _arms.Paint(color);
        ViewmodelMaterial.Apply(_arms);
    }

    /// <summary>0 to 1 through the time between shots after a shot; 0 when idle.</summary>
    private float CycleProgress() => _cycleLeft > 0f && _cycleSeconds > 0f ? 1f - _cycleLeft / _cycleSeconds : 0f;

    /// <summary>1 as the weapon is taken in hand, down to 0 once it is up.</summary>
    private float DrawProgress() => _drawLeft > 0f && _drawSeconds > 0f ? _drawLeft / _drawSeconds : 0f;

    /// <summary>
    /// The gun's place for a reload <paramref name="reload"/> through, 0 to 1: at the hip or, <paramref name="scope"/>
    /// of the way, at the eye; worked between shots, lowered while drawn. A pump slides the left hand along the gun.
    /// </summary>
    private void Pose(float reload, float scope)
    {
        var low = Mathf.SmoothStep(0f, DipInEnd, reload) * (1f - Mathf.SmoothStep(DipOutStart, DipOutEnd, reload));
        var bump = Pulse(reload, MagazineInStart, MagazineInEnd);
        var rack = Pulse(reload, RackStart, RackEnd);
        var worked = Pulse(CycleProgress(), _motion.CycleStart, _motion.CycleEnd);
        var drawn = Mathf.Ease(DrawProgress(), 2f);
        var held = _hold.Hip.InterpolateWith(ScopedPose(), scope);
        var offset = _motion.ReloadDip * low + new Vector3(0f, MagazineBump * bump, RackBack * rack)
            + _motion.CycleOffset * worked + _motion.DrawDrop * drawn;
        var tilt = Basis.FromEuler(_motion.ReloadTilt * low + new Vector3(RackPitch * rack, 0f, 0f)
            + _motion.CycleTurn * worked + _motion.DrawTilt * drawn);
        _hold.Transform = new Transform3D(held.Basis * tilt, held.Origin + offset);
        if (_hold.LeftHand != null)
        {
            _hold.LeftHand.Position = _leftHandRest + _motion.LeftHandCycle * worked;
        }
    }

    /// <summary>
    /// The gun scoped: the line from its rear sight to its front sight on the view axis, pointing ahead, the rear
    /// sight the hold's sight distance ahead of the eye, so the sights sit on the screen's center whatever the field
    /// of view. The hold's pose: the gun may sit off the hold's origin.
    /// </summary>
    private Transform3D ScopedPose()
    {
        var weapon = Weapon.Of(_weaponId);
        var back = (weapon.RearSight - weapon.FrontSight).Normalized();
        var right = Vector3.Up.Cross(back).Normalized();
        var turn = new Basis(right, back.Cross(right), back).Transposed();
        var gun = new Transform3D(turn, new Vector3(0f, 0f, -_hold.SightDistance) - turn * weapon.RearSight);
        return gun * _hold.Gun.Transform.AffineInverse();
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
