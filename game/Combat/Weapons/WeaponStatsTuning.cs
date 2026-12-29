using Game.Simulation;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// One weapon's balance, edited in the inspector inside <see cref="WeaponTuning"/>. Defaults come from
/// <see cref="WeaponCatalog"/>; hit points, meters, seconds.
/// </summary>
[GlobalClass]
public partial class WeaponStatsTuning : Resource
{
    private static readonly WeaponStats Defaults = WeaponCatalog.Stats(WeaponCatalog.Loadout);

    public WeaponStatsTuning()
    {
    }

    /// <summary>A tuning that starts from <paramref name="weapon"/>'s values in the catalog.</summary>
    public WeaponStatsTuning(WeaponId weapon)
    {
        var stats = WeaponCatalog.Stats(weapon);
        Weapon = weapon;
        ShotTime = SimulationRate.ToSeconds(stats.ShotTicks);
        ReloadTime = SimulationRate.ToSeconds(stats.ReloadTicks);
        Range = stats.Range;
        ScopeZoom = stats.ScopeZoom;
        HeadDamage = stats.HeadDamage;
        ChestDamage = stats.ChestDamage;
        HandsDamage = stats.HandsDamage;
        LegsDamage = stats.LegsDamage;
    }

    /// <summary>Which weapon this tunes.</summary>
    [Export]
    public WeaponId Weapon { get; set; } = WeaponCatalog.Loadout;

    [ExportGroup("Firing")]
    [Export(PropertyHint.Range, "0.02,2,0.01,suffix:s")]
    public float ShotTime { get; set; } = SimulationRate.ToSeconds(Defaults.ShotTicks);

    [Export(PropertyHint.Range, "0,5,0.05,suffix:s")]
    public float ReloadTime { get; set; } = SimulationRate.ToSeconds(Defaults.ReloadTicks);

    [Export(PropertyHint.Range, "1,500,1,suffix:m")]
    public float Range { get; set; } = Defaults.Range;

    [Export(PropertyHint.Range, "1,4,0.05,suffix:x")]
    public float ScopeZoom { get; set; } = Defaults.ScopeZoom;

    [ExportGroup("Damage")]
    [Export(PropertyHint.Range, "0,200,1")]
    public int HeadDamage { get; set; } = Defaults.HeadDamage;

    [Export(PropertyHint.Range, "0,200,1")]
    public int ChestDamage { get; set; } = Defaults.ChestDamage;

    [Export(PropertyHint.Range, "0,200,1")]
    public int HandsDamage { get; set; } = Defaults.HandsDamage;

    [Export(PropertyHint.Range, "0,200,1")]
    public int LegsDamage { get; set; } = Defaults.LegsDamage;
}
