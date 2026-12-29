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

    /// <summary>Once, before any tick: the tuning a match plays with.</summary>
    public static void Apply(WeaponTuning tuning)
    {
        RespawnTicks = SimulationRate.ToTicks(tuning.RespawnTime);
    }
}
