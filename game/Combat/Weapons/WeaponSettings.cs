using Game.Combat.Hits;
using Game.Simulation;

namespace Game.Combat.Weapons;

/// <summary>
/// Combat rules shared by every weapon, in seconds (as ticks) and hit points; each weapon's own numbers are in
/// <see cref="WeaponCatalog"/>, the hitbox in <see cref="Hitboxes"/>. Constants shape the protocol. Properties
/// are balance: their defaults are here, the game overrides them once at start from <see cref="WeaponTuning"/>
/// and never again.
/// </summary>
public static class WeaponSettings
{
    /// <summary>Sent in snapshots: a change is a protocol change.</summary>
    public const int MaxHealth = 100;

    public static int RespawnTicks { get; private set; } = SimulationRate.ToTicks(2.0);

    /// <summary>A weapon picked up off the map comes back after this long.</summary>
    public static int PickupRespawnTicks { get; private set; } = SimulationRate.ToTicks(20.0);

    /// <summary>Meters per second a landing may stop unhurt: a drop of about 10 m.</summary>
    public static float SafeFallSpeed { get; private set; } = 22f;

    /// <summary>Hit points per meter per second a landing stops beyond <see cref="SafeFallSpeed"/>.</summary>
    public static float FallDamagePerSpeed { get; private set; } = 10f;

    /// <summary>Hit points a kill gives back to the killer, up to <see cref="MaxHealth"/>.</summary>
    public static int KillHeal { get; private set; } = 25;

    /// <summary>Hit points a strike (a kick) takes, wherever it lands.</summary>
    public static int StrikeDamage { get; private set; } = 35;

    /// <summary>A strike is ready again this long after the last one, and never before its kick is over.</summary>
    public static int StrikeCooldownTicks { get; private set; } = SimulationRate.ToTicks(1.5);

    /// <summary>How long a strike's kick lasts: no shot meanwhile, the body is busy with it.</summary>
    public static int StrikeRecoveryTicks { get; private set; } = SimulationRate.ToTicks(0.45);

    /// <summary>Meters from the eye a strike reaches.</summary>
    public static float StrikeRange { get; private set; } = 1.6f;

    /// <summary>
    /// Meters around the aim a strike still lands: it is judged against the whole body's box grown by this, not
    /// the hitboxes, so a blow needs no aim to speak of.
    /// </summary>
    public static float StrikeRadius { get; private set; } = 0.4f;

    /// <summary>Meters per second a strike pushes its victim along the ground, away from the striker.</summary>
    public static float StrikeKnockback { get; private set; } = 9f;

    /// <summary>Meters per second a strike lifts its victim.</summary>
    public static float StrikeLift { get; private set; } = 3f;

    /// <summary>
    /// The most a new projectile is flown ahead to make up for its shooter's lag (Quake Live's "lag haxx"): as far as
    /// the others were drawn behind on the shooter's screen, up to this. A shooter lagging more leads the rest.
    /// </summary>
    public static int ProjectileCatchUpTicks { get; private set; } = SimulationRate.ToTicks(0.1);

    /// <summary>Once, before any tick: the tuning a match plays with.</summary>
    public static void Apply(WeaponTuning tuning)
    {
        RespawnTicks = SimulationRate.ToTicks(tuning.RespawnTime);
        PickupRespawnTicks = SimulationRate.ToTicks(tuning.PickupRespawnTime);
        SafeFallSpeed = tuning.SafeFallSpeed;
        FallDamagePerSpeed = tuning.FallDamagePerSpeed;
        KillHeal = tuning.KillHeal;
        StrikeDamage = tuning.StrikeDamage;
        StrikeCooldownTicks = SimulationRate.ToTicks(tuning.StrikeCooldown);
        StrikeRecoveryTicks = SimulationRate.ToTicks(tuning.StrikeRecovery);
        StrikeRange = tuning.StrikeRange;
        StrikeRadius = tuning.StrikeRadius;
        StrikeKnockback = tuning.StrikeKnockback;
        StrikeLift = tuning.StrikeLift;
        ProjectileCatchUpTicks = SimulationRate.ToTicks(tuning.ProjectileCatchUp);
    }
}
