using Game.Simulation;

using Godot;
using Godot.Collections;

namespace Game.Combat.Weapons;

/// <summary>
/// Combat balance, edited in the inspector and saved as a .tres: the shared rules (defaults from
/// <see cref="WeaponSettings"/>) and one entry per weapon (defaults from <see cref="WeaponCatalog"/>).
/// </summary>
[GlobalClass]
public partial class WeaponTuning : Resource
{
    [ExportGroup("Rules")]
    [Export(PropertyHint.Range, "0,30,0.05,suffix:s")]
    public float RespawnTime { get; set; } = SimulationRate.ToSeconds(WeaponSettings.RespawnTicks);

    [Export(PropertyHint.Range, "0,120,0.5,suffix:s")]
    public float PickupRespawnTime { get; set; } = SimulationRate.ToSeconds(WeaponSettings.PickupRespawnTicks);

    [Export(PropertyHint.Range, "5,60,0.5,suffix:m/s")]
    public float SafeFallSpeed { get; set; } = WeaponSettings.SafeFallSpeed;

    [Export(PropertyHint.Range, "0,50,0.5")]
    public float FallDamagePerSpeed { get; set; } = WeaponSettings.FallDamagePerSpeed;

    /// <summary>A weapon without an entry plays with its catalog values.</summary>
    [ExportGroup("Weapons")]
    [Export]
    public Array<WeaponStatsTuning> Weapons { get; set; } = CatalogWeapons();

    private static Array<WeaponStatsTuning> CatalogWeapons()
    {
        var weapons = new Array<WeaponStatsTuning>();
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            weapons.Add(new WeaponStatsTuning(weapon.Id));
        }

        return weapons;
    }
}
