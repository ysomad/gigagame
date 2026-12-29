using Game.Combat.Hits;
using Game.Simulation;

namespace Game.Combat.Weapons;

/// <summary>
/// One weapon's balance in ticks, meters and hit points. Properties with a setter are tunable: the
/// game overrides them once at start from a <see cref="WeaponStatsTuning"/> and never again; their
/// starting values are in <see cref="WeaponCatalog"/>.
/// </summary>
public sealed class WeaponStats
{
    public WeaponStats(
        int magazine,
        double shotTime,
        double reloadTime,
        float range,
        float scopeZoom,
        int headDamage,
        int chestDamage,
        int handsDamage,
        int legsDamage)
    {
        Magazine = magazine;
        ShotTicks = SimulationRate.ToTicks(shotTime);
        ReloadTicks = SimulationRate.ToTicks(reloadTime);
        Range = range;
        ScopeZoom = scopeZoom;
        HeadDamage = headDamage;
        ChestDamage = chestDamage;
        HandsDamage = handsDamage;
        LegsDamage = legsDamage;
    }

    /// <summary>Sent in snapshots: at most <see cref="WeaponCatalog.MaxMagazine"/>.</summary>
    public int Magazine { get; }

    /// <summary>From one shot to the next.</summary>
    public int ShotTicks { get; private set; }

    public int ReloadTicks { get; private set; }

    public float Range { get; private set; }

    /// <summary>How much the view zooms while scoped: the tangent of half the field of view is divided by it.</summary>
    public float ScopeZoom { get; private set; }

    public int HeadDamage { get; private set; }

    public int ChestDamage { get; private set; }

    public int HandsDamage { get; private set; }

    public int LegsDamage { get; private set; }

    public int Damage(BodyPart part) => part switch
    {
        BodyPart.Head => HeadDamage,
        BodyPart.Hands => HandsDamage,
        BodyPart.Legs => LegsDamage,
        _ => ChestDamage,
    };

    /// <summary>Once, before any tick: the tuning a match plays with.</summary>
    public void Apply(WeaponStatsTuning tuning)
    {
        ShotTicks = SimulationRate.ToTicks(tuning.ShotTime);
        ReloadTicks = SimulationRate.ToTicks(tuning.ReloadTime);
        Range = tuning.Range;
        ScopeZoom = tuning.ScopeZoom;
        HeadDamage = tuning.HeadDamage;
        ChestDamage = tuning.ChestDamage;
        HandsDamage = tuning.HandsDamage;
        LegsDamage = tuning.LegsDamage;
    }
}
