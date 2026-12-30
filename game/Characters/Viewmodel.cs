using Game.Assets;
using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using Godot;

namespace Game.Characters;

/// <summary>
/// The own weapon in first person, a child of the main camera, the eye at its origin. Each gun comes as its viewmodel
/// (<see cref="ViewmodelSetup"/>): the gun where the eye sees it at the hip, the hands on it, the shoulders and elbows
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

    // A strike is a buttstroke, as parts of its time: drawn back, then the gun turns about its grip and drives its butt
    // forward at the middle of the view; it stops dead there (bouncing back off a body it struck), and eases back. A
    // long gun turns across the view, muzzle swinging left, its stock leading; a pistol tips muzzle up, the bottom of
    // its grip leading. Turns are pitch, yaw and roll.
    private const float StrikeWindUpEnd = 0.16f;
    private const float StrikeThrustEnd = 0.3f;
    private const float StrikeImpactEnd = 0.42f;
    private static readonly StrikeMove LongGunStrike = new(
        WindUpOffset: new Vector3(0.06f, -0.04f, 0.08f),
        WindUpTurn: new Vector3(0.05f, -0.3f, 0.3f),
        ThrustOffset: new Vector3(-0.12f, 0.06f, -0.24f),
        ThrustTurn: new Vector3(0.1f, 1.75f, 0.25f));
    private static readonly StrikeMove PistolStrike = new(
        WindUpOffset: new Vector3(0.03f, 0.03f, 0.07f),
        WindUpTurn: new Vector3(-0.35f, -0.1f, 0.2f),
        ThrustOffset: new Vector3(-0.1f, 0f, -0.2f),
        ThrustTurn: new Vector3(0.9f, 0.5f, 0.6f));

    /// <summary>Struck a body: knocked back this far at the impact, shaking as it settles.</summary>
    private static readonly Vector3 StrikeReboundOffset = new(0.015f, 0.01f, 0.05f);
    private const float StrikeReboundPitch = -0.12f;
    private const float StrikeShakeHertz = 38f;
    private const float StrikeShake = 0.012f;

    /// <summary>Missed: carried on a little past the end of the thrust by its own weight.</summary>
    private static readonly Vector3 StrikeFollowThroughOffset = new(-0.02f, -0.01f, -0.04f);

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

    /// <summary>Each gun's viewmodel, made the first time it is held and kept, hidden, when another is.</summary>
    private readonly ViewmodelSetup?[] _setups = new ViewmodelSetup?[(int)WeaponCatalog.LastId + 1];

    private ViewmodelSetup _setup = null!;
    private WeaponId _weaponId;

    /// <summary>The left wrist as the viewmodel places it, before a pump slides it along the gun.</summary>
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
    private bool _strikeConnects;

    /// <summary>Seconds of a late impact left: the server says the strike landed where it looked like a miss.</summary>
    private float _lateImpactLeft;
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
    public Vector3 Muzzle => _setup.Gun.GlobalTransform * Weapon.Of(_weaponId).Muzzle;

    /// <summary>The held weapon's model as this layer draws it.</summary>
    public Node3D WeaponModel => _setup.Gun;

    /// <summary>Whether the arms are drawn; they still follow the viewmodel either way.</summary>
    public bool ShowArms
    {
        get => _arms.Visible;
        set => _arms.Visible = value;
    }

    /// <summary>How far, in meters, the hands are drawn from where the viewmodel puts them: for checks.</summary>
    public float GripError => _arms.GripError;

    public override void _Ready()
    {
        AddChild(_rig);
        AddChild(_arms);
        ModelLoader.SetShadowCasting(_arms, GeometryInstance3D.ShadowCastingSetting.Off);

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
        StrikePose(out var strikeOffset, out var strikeTurn);
        _strikeLeft -= delta;
        _lateImpactLeft -= delta;
        var offset = _motion.KickOffset.Lerp(ScopedKickOffset, scope) * kick + bob * motion + strikeOffset;
        var pivot = new Vector3(0f, 0f, -_setup.SightDistance) * scope;
        var kickPitch = _motion.KickPitch * kick * Mathf.Lerp(1f, ScopedKickPitch, scope);
        var kickTurn = new Basis(Vector3.Right, kickPitch);
        var sway = Basis.FromEuler(new Vector3(_sway.Y, _sway.X, 0f) * motion);
        var grip = _setup.Transform * _setup.Gun.Position;
        var strike = Basis.FromEuler(strikeTurn);
        _rig.Transform = new Transform3D(Basis.Identity, offset)
            * new Transform3D(strike, grip - strike * grip)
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

    /// <summary>
    /// A strike: a buttstroke that takes as long as no shot can come. <paramref name="connects"/>: it looks to land
    /// on someone, so it stops on them with a jolt.
    /// </summary>
    public void Strike(bool connects)
    {
        _strikeSeconds = Mathf.Max(SimulationRate.ToSeconds(WeaponSettings.StrikeRecoveryTicks), 0.05f);
        _strikeLeft = _strikeSeconds;
        _strikeConnects = connects;
    }

    /// <summary>Seconds from the start of a strike to its impact, the end of the thrust.</summary>
    public float StrikeImpactSeconds =>
        Mathf.Max(SimulationRate.ToSeconds(WeaponSettings.StrikeRecoveryTicks), 0.05f) * StrikeThrustEnd;

    /// <summary>The server says the own strike landed though it looked like a miss: the jolt comes now.</summary>
    public void StrikeLanded()
    {
        if (!_strikeConnects)
        {
            _lateImpactLeft = (StrikeImpactEnd - StrikeThrustEnd) * _strikeSeconds;
        }
    }

    /// <summary>
    /// How hard the impact of a strike that landed is felt now, 1 at the moment it hits, falling to 0: for the camera.
    /// </summary>
    public float StrikeImpact
    {
        get
        {
            var impactSeconds = (StrikeImpactEnd - StrikeThrustEnd) * _strikeSeconds;
            if (_lateImpactLeft > 0f)
            {
                return _lateImpactLeft / impactSeconds;
            }

            if (!_strikeConnects || _strikeLeft <= 0f)
            {
                return 0f;
            }

            var progress = 1f - _strikeLeft / _strikeSeconds;
            return progress < StrikeThrustEnd || progress >= StrikeImpactEnd
                ? 0f
                : 1f - (progress - StrikeThrustEnd) / (StrikeImpactEnd - StrikeThrustEnd);
        }
    }

    /// <summary>
    /// Where the buttstroke is now, as an offset and a turn (pitch, yaw, roll) about the grip: wound up, thrust, the
    /// impact, then eased back to rest; nothing when not striking.
    /// </summary>
    private void StrikePose(out Vector3 offset, out Vector3 turn)
    {
        offset = Vector3.Zero;
        turn = Vector3.Zero;
        if (_strikeLeft <= 0f)
        {
            AddLateImpact(ref offset, ref turn);
            return;
        }

        var progress = 1f - _strikeLeft / _strikeSeconds;
        var move = WeaponCatalog.Of(_weaponId).Family == WeaponFamily.Pistol ? PistolStrike : LongGunStrike;
        if (progress < StrikeWindUpEnd)
        {
            var windUp = Mathf.SmoothStep(0f, 1f, progress / StrikeWindUpEnd);
            offset = move.WindUpOffset * windUp;
            turn = move.WindUpTurn * windUp;
            return;
        }

        if (progress < StrikeThrustEnd)
        {
            // Fast from the start and slowing into the end: the weight is all in the drive.
            var thrust = Mathf.Ease((progress - StrikeWindUpEnd) / (StrikeThrustEnd - StrikeWindUpEnd), 0.3f);
            offset = move.WindUpOffset.Lerp(move.ThrustOffset, thrust);
            turn = move.WindUpTurn.Lerp(move.ThrustTurn, thrust);
            return;
        }

        var rest = progress < StrikeImpactEnd
            ? 1f
            : 1f - Mathf.SmoothStep(0f, 1f, (progress - StrikeImpactEnd) / (1f - StrikeImpactEnd));
        offset = move.ThrustOffset * rest;
        turn = move.ThrustTurn * rest;
        if (progress >= StrikeImpactEnd)
        {
            AddLateImpact(ref offset, ref turn);
            return;
        }

        var impact = (progress - StrikeThrustEnd) / (StrikeImpactEnd - StrikeThrustEnd);
        if (_strikeConnects)
        {
            var sinceHit = (progress - StrikeThrustEnd) * _strikeSeconds;
            AddRebound(ref offset, ref turn, 1f - impact, sinceHit);
        }
        else
        {
            offset += StrikeFollowThroughOffset * Mathf.Sin(impact * Mathf.Pi);
        }

        AddLateImpact(ref offset, ref turn);
    }

    /// <summary>
    /// Knocked back off the body, <paramref name="strength"/> 1 at the hit, shaking hard as it dies away;
    /// <paramref name="seconds"/> since the hit.
    /// </summary>
    private static void AddRebound(ref Vector3 offset, ref Vector3 turn, float strength, float seconds)
    {
        var jolt = Mathf.Ease(strength, 2f);
        var shake = Mathf.Sin(seconds * StrikeShakeHertz * Mathf.Tau) * StrikeShake * jolt;
        offset += StrikeReboundOffset * jolt + new Vector3(shake, shake * 0.6f, 0f);
        turn.X += StrikeReboundPitch * jolt;
    }

    /// <summary>The rebound, coming late for a strike the server says landed after it looked like a miss.</summary>
    private void AddLateImpact(ref Vector3 offset, ref Vector3 turn)
    {
        if (_lateImpactLeft <= 0f)
        {
            return;
        }

        var impactSeconds = (StrikeImpactEnd - StrikeThrustEnd) * _strikeSeconds;
        AddRebound(ref offset, ref turn, _lateImpactLeft / impactSeconds, impactSeconds - _lateImpactLeft);
    }

    /// <summary>A foot touched down: the bob is at its lowest now, whatever its own rhythm drifted to.</summary>
    public void Step()
    {
        _bobPhase = Mathf.Wrap(Mathf.Round(_bobPhase / Mathf.Pi) * Mathf.Pi, 0f, Mathf.Tau);
    }

    /// <summary>
    /// Under the join cover: every gun's viewmodel made and drawn, so none is loaded or has its pipelines built
    /// in a fight. <see cref="EndWarmUp"/> hides all but the one in hand.
    /// </summary>
    public void WarmUp()
    {
        for (var weapon = 0; weapon < _setups.Length; weapon++)
        {
            SetupOf((WeaponId)weapon).Visible = true;
        }
    }

    public void EndWarmUp()
    {
        foreach (var setup in _setups)
        {
            if (setup != null)
            {
                setup.Visible = setup == _setup;
            }
        }
    }

    /// <summary><paramref name="weapon"/>'s viewmodel, made the first time.</summary>
    private ViewmodelSetup SetupOf(WeaponId weapon)
    {
        if (_setups[(int)weapon] is not { } setup)
        {
            setup = ViewmodelSetup.Instantiate(weapon);
            setup.Visible = false;
            _rig.AddChild(setup);
            AddChild(setup.TakeEye());
            ModelLoader.SetShadowCasting(setup, GeometryInstance3D.ShadowCastingSetting.Off);
            ViewmodelMaterial.Apply(setup);
            _setups[(int)weapon] = setup;
        }

        return setup;
    }

    /// <summary>Takes <paramref name="weapon"/> in hand: its viewmodel, its eye at the view.</summary>
    private void Take(WeaponId weapon)
    {
        if (_setup != null)
        {
            _setup.Visible = false;
        }

        _weaponId = weapon;
        var setup = SetupOf(weapon);
        setup.Visible = true;
        _setup = setup;
        _leftHandRest = setup.LeftHand?.Position ?? Vector3.Zero;
        _arms.Hold(setup, setup.Eye);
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
        var held = _setup.Hip.InterpolateWith(ScopedPose(), scope);
        var offset = _motion.ReloadDip * low + new Vector3(0f, MagazineBump * bump, RackBack * rack)
            + _motion.CycleOffset * worked + _motion.DrawDrop * drawn;
        var tilt = Basis.FromEuler(_motion.ReloadTilt * low + new Vector3(RackPitch * rack, 0f, 0f)
            + _motion.CycleTurn * worked + _motion.DrawTilt * drawn);
        _setup.Transform = new Transform3D(held.Basis * tilt, held.Origin + offset);
        if (_setup.LeftHand != null)
        {
            _setup.LeftHand.Position = _leftHandRest + _motion.LeftHandCycle * worked;
        }
    }

    /// <summary>
    /// The gun scoped: the line from its rear sight to its front sight on the view axis, pointing ahead, the rear
    /// sight the viewmodel's sight distance ahead of the eye, so the sights sit on the screen's center whatever the field
    /// of view. The viewmodel's pose: the gun may sit off its origin.
    /// </summary>
    private Transform3D ScopedPose()
    {
        var weapon = Weapon.Of(_weaponId);
        var back = (weapon.RearSight - weapon.FrontSight).Normalized();
        var right = Vector3.Up.Cross(back).Normalized();
        var turn = new Basis(right, back.Cross(right), back).Transposed();
        var gun = new Transform3D(turn, new Vector3(0f, 0f, -_setup.SightDistance) - turn * weapon.RearSight);
        return gun * _setup.Gun.Transform.AffineInverse();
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

    /// <summary>A buttstroke's two key poses, as offsets and turns (pitch, yaw, roll) about the grip.</summary>
    private readonly record struct StrikeMove(
        Vector3 WindUpOffset, Vector3 WindUpTurn, Vector3 ThrustOffset, Vector3 ThrustTurn);
}
