using Game.Physics;
using Game.Simulation;

using Godot;

namespace Game.Movement;

/// <summary>
/// Movement numbers in meters and seconds (as ticks). Classic values are given in units (32 per meter).
/// Constants shape the hull, the map and the protocol. Properties are feel: their defaults are here, the
/// game overrides them once at start from <see cref="MovementTuning"/> and never again.
/// </summary>
public static class MovementSettings
{
    /// <summary>Classic map units per meter: a 56-unit player is 1.75 m tall.</summary>
    public const float UnitsPerMeter = 32f;

    /// <summary>2000 units/s; stays below the snapshot's velocity limit.</summary>
    public const float MaxSpeed = 2000f / UnitsPerMeter;

    public const float StepHeight = 18f / UnitsPerMeter;

    /// <summary>Ground is walkable up to about 45 degrees.</summary>
    public const float MinWalkNormalY = 0.7f;

    /// <summary>
    /// Players stand and collide this much bigger than the classic 56-unit player, so they are easier to
    /// see and hit; their models are imported at the same scale. Speeds and step height keep classic
    /// values, and the low hull keeps its height, so maps play the same.
    /// </summary>
    public const float PlayerScale = 1.25f;

    public const float HullHalfWidth = 15f / UnitsPerMeter * PlayerScale;
    public const float HullHeight = 56f / UnitsPerMeter * PlayerScale;
    public const float EyeHeight = 50f / UnitsPerMeter * PlayerScale;

    /// <summary>
    /// Hull while crouching: 59% of standing, so a crouch looks and feels like one; fits under a 1.35 m
    /// ceiling.
    /// </summary>
    public const float CrouchHullHeight = 1.3f;

    public const float CrouchEyeHeight = 1.1f;

    /// <summary>Hull while sliding or crawling: fits under a 1 m gap, which a crouch does not.</summary>
    public const float LowHullHeight = 0.8f;

    public const float LowEyeHeight = 0.6f;

    /// <summary>
    /// Gap kept between the hull and what it hits. Must stay above half a position quantization step,
    /// so snapping never pushes the hull into a wall.
    /// </summary>
    public const float SkinWidth = 1f / 512f;

    /// <summary>How far below the feet ground still counts as standing on it.</summary>
    public const float GroundProbe = 1f / 64f;

    public static readonly ShapeDescription Hull =
        ShapeDescription.Box(new Vector3(HullHalfWidth, HullHeight / 2f, HullHalfWidth));

    public static readonly ShapeDescription CrouchHull =
        ShapeDescription.Box(new Vector3(HullHalfWidth, CrouchHullHeight / 2f, HullHalfWidth));

    private static readonly ShapeDescription LowHull =
        ShapeDescription.Box(new Vector3(HullHalfWidth, LowHullHeight / 2f, HullHalfWidth));

    /// <summary>Ground speed, and the speed air strafing works with.</summary>
    public static float WalkSpeed { get; private set; } = 320f / UnitsPerMeter;

    /// <summary>Ground speed while Sprint is held and the player moves.</summary>
    public static float SprintSpeed { get; private set; } = 480f / UnitsPerMeter;

    public static float StopSpeed { get; private set; } = 100f / UnitsPerMeter;

    public static float Gravity { get; private set; } = 800f / UnitsPerMeter;

    /// <summary>Above classic 270: the apex (about 1.64 m) clears DevArena's 1.5 m tunnel roof.</summary>
    public static float JumpSpeed { get; private set; } = 290f / UnitsPerMeter;

    public static float GroundAcceleration { get; private set; } = 10f;

    /// <summary>As in CS 1.6 (sv_airaccelerate 10): turns hard in the air, gains speed only by strafing.</summary>
    public static float AirAcceleration { get; private set; } = 10f;

    /// <summary>
    /// Most speed air acceleration adds along the wish direction, 30 units/s as in Half-Life: holding forward
    /// in the air barely speeds up, strafing while turning does.
    /// </summary>
    public static float AirSpeedCap { get; private set; } = 30f / UnitsPerMeter;

    public static float Friction { get; private set; } = 6f;

    /// <summary>Ground speed limit while crouching, and the most a slide can steer to.</summary>
    public static float CrouchSpeed { get; private set; } = 4f;

    /// <summary>A slide starts on the ground at this speed or faster, from a sprint only.</summary>
    public static float SlideStartSpeed { get; private set; } = 8f;

    /// <summary>A slide ends below this speed.</summary>
    public static float SlideEndSpeed { get; private set; } = 4f;

    /// <summary>Share of <see cref="Friction"/> early in a slide, for <see cref="SlideEasyTicks"/>.</summary>
    public static float SlideFrictionScale { get; private set; } = 0.1f;

    /// <summary>
    /// Share of <see cref="Friction"/> once the easy part of a slide is over and it is not going downhill: it
    /// soon ends on flat ground or uphill.
    /// </summary>
    public static float SlideLateFrictionScale { get; private set; } = 0.5f;

    /// <summary>How long a slide keeps <see cref="SlideFrictionScale"/> before the late friction.</summary>
    public static int SlideEasyTicks { get; private set; } = SimulationRate.ToTicks(0.5);

    /// <summary>
    /// Degrees per second strafing turns a slide, left or right of where it goes; the view never steers it.
    /// </summary>
    public static float SlideTurnRate { get; private set; } = 30f;

    /// <summary>Degrees the view can turn left or right of where a slide goes.</summary>
    public static float SlideLookLimit { get; private set; } = 90f;

    /// <summary>Speed added along the movement when a slide starts.</summary>
    public static float SlideBoost { get; private set; } = 5f;

    /// <summary>
    /// A slide starts when Sprint is released while sprinting and pressed again within this time, and only
    /// at <see cref="SlideStartSpeed"/> or faster.
    /// </summary>
    public static int SlideTapWindowTicks { get; private set; } = SimulationRate.ToTicks(0.25);

    /// <summary>After a slide ends, this long before the next can start; crouching meanwhile only crouches.</summary>
    public static int SlideCooldownTicks { get; private set; } = SimulationRate.ToTicks(1.0);

    /// <summary>
    /// Crouch spam, as in CS: each drop from standing into a crouch or slide costs this much time, and at most
    /// <see cref="CrouchCostLimitTicks"/> of cost can be owed. Two quick crouches pass, then one per cost.
    /// </summary>
    public static int CrouchCostTicks { get; private set; } = SimulationRate.ToTicks(0.3);

    public static int CrouchCostLimitTicks => CrouchCostTicks * 2;

    /// <summary>Every hull shape the physics world must know.</summary>
    public static ShapeDescription[] AllHulls() => new[] { Hull, CrouchHull, LowHull };

    public static float HullHeightOf(Stance stance) => stance switch
    {
        Stance.Standing => HullHeight,
        Stance.Crouching => CrouchHullHeight,
        _ => LowHullHeight,
    };

    public static float EyeHeightOf(Stance stance) => stance switch
    {
        Stance.Standing => EyeHeight,
        Stance.Crouching => CrouchEyeHeight,
        _ => LowEyeHeight,
    };

    public static ShapeDescription HullOf(Stance stance) => stance switch
    {
        Stance.Standing => Hull,
        Stance.Crouching => CrouchHull,
        _ => LowHull,
    };

    /// <summary>Sliding or crawling: the lowest hull, the lying pose.</summary>
    public static bool IsLow(Stance stance) => stance is Stance.Sliding or Stance.Crawling;

    /// <summary>Once, before any tick: the tuning a match plays with.</summary>
    public static void Apply(MovementTuning tuning)
    {
        WalkSpeed = tuning.WalkSpeed;
        SprintSpeed = tuning.SprintSpeed;
        StopSpeed = tuning.StopSpeed;
        Gravity = tuning.Gravity;
        JumpSpeed = tuning.JumpSpeed;
        GroundAcceleration = tuning.GroundAcceleration;
        AirAcceleration = tuning.AirAcceleration;
        AirSpeedCap = tuning.AirSpeedCap;
        Friction = tuning.Friction;
        CrouchSpeed = tuning.CrouchSpeed;
        SlideStartSpeed = tuning.SlideStartSpeed;
        SlideEndSpeed = tuning.SlideEndSpeed;
        SlideFrictionScale = tuning.SlideFrictionScale;
        SlideLateFrictionScale = tuning.SlideLateFrictionScale;
        SlideEasyTicks = SimulationRate.ToTicks(tuning.SlideEasyTime);
        SlideTurnRate = tuning.SlideTurnRate;
        SlideLookLimit = tuning.SlideLookLimit;
        SlideBoost = tuning.SlideBoost;
        SlideTapWindowTicks = SimulationRate.ToTicks(tuning.SlideTapWindow);
        SlideCooldownTicks = SimulationRate.ToTicks(tuning.SlideCooldown);
        CrouchCostTicks = SimulationRate.ToTicks(tuning.CrouchCost);
    }
}
