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

    /// <summary>Once, before any tick: the tuning a match plays with.</summary>
    public static void Apply(WeaponTuning tuning)
    {
        RespawnTicks = SimulationRate.ToTicks(tuning.RespawnTime);
        PickupRespawnTicks = SimulationRate.ToTicks(tuning.PickupRespawnTime);
        SafeFallSpeed = tuning.SafeFallSpeed;
        FallDamagePerSpeed = tuning.FallDamagePerSpeed;
    }
}
