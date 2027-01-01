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
    // A strike is a kick, drawn by the own body (the clip others see); the gun stays still. As parts of its time: the
    // leg drives out until the impact, then draws back while the camera's jolt, if it struck someone, dies away.
    private const float StrikeThrustEnd = 0.3f;
    private const float StrikeImpactEnd = 0.7f;

    private const float SwayPerRadianPerSecond = 0.02f;
    private const float SwayLimit = 0.08f;
    private const float SettlePerSecond = 12f;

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

        Bob(own, onGround, delta);
        Sway(look, delta);
        var moment = new ViewmodelMoment
        {
            Reload = PlayerCombat.ReloadProgress(own, tick),
            Cycle = CycleProgress(),
            Draw = DrawProgress(),
            Kick = _kickLeft > 0f ? _kickLeft / _motion.KickSeconds : 0f,
            BobPhase = _bobPhase,
            BobWeight = _bobWeight,
            Sway = _sway,
            Scope = scope,
        };
        _cycleLeft -= delta;
        _drawLeft -= delta;
        _kickLeft -= delta;
        _strikeLeft -= delta;
        _lateImpactLeft -= delta;
        var weapon = Weapon.Of(_weaponId);
        var scoped = ViewmodelPose.Scoped(
            weapon.RearSight, weapon.FrontSight, _setup.SightDistance, _setup.Gun.Transform);
        _setup.Transform = ViewmodelPose.Held(_motion, _setup.Hip, scoped, moment);
        _setup.LeftHand?.Position = ViewmodelPose.LeftHand(_motion, _leftHandRest, moment);

        _rig.Transform = ViewmodelPose.Rig(_motion, _setup.SightDistance, moment);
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
    /// A strike: a kick that takes as long as no shot can come. <paramref name="connects"/>: it looks to land on
    /// someone, so the camera jolts at its impact (<see cref="StrikeImpact"/>).
    /// </summary>
    public void Strike(bool connects)
    {
        _strikeSeconds = Mathf.Max(SimulationRate.ToSeconds(WeaponSettings.StrikeRecoveryTicks), 0.05f);
        _strikeLeft = _strikeSeconds;
        _strikeConnects = connects;
    }

    /// <summary>Seconds from the start of a strike to its impact, the end of the thrust.</summary>
    public static float StrikeImpactSeconds =>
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
            setup?.Visible = setup == _setup;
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
        _setup?.Visible = false;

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

    /// <summary>A dip each step and a sway every two, at the footstep rhythm, faded in and out.</summary>
    private void Bob(in PlayerState own, bool onGround, float delta)
    {
        var speed = PlayerMovement.HorizontalSpeed(own.Velocity);
        var walking = onGround && own.Stance != Stance.Sliding;
        var weight = walking ? Mathf.Clamp(speed / MovementSettings.WalkSpeed, 0f, 1f) : 0f;
        _bobWeight = Mathf.Lerp(_bobWeight, weight, Settle(delta));
        _bobPhase = Mathf.Wrap(_bobPhase + speed * delta * Mathf.Pi / ViewmodelPose.BobStepDistance, 0f, Mathf.Tau);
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
