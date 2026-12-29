using Game.Assets;
using Game.Audio;
using Game.UI;

using System;

using Godot;

namespace Game.Combat;

/// <summary>
/// The one place weapons are defined: one entry per <see cref="WeaponId"/>, in its order. A new weapon is
/// an id, an entry here and, for its look, a scene; its tuning entry is made in the inspector.
/// </summary>
public static class WeaponCatalog
{
    /// <summary>Sent in snapshots: the largest magazine of any weapon. A change is a protocol change.</summary>
    public const int MaxMagazine = 12;

    /// <summary>The last id, for sending ids in range.</summary>
    public const WeaponId LastId = WeaponId.Pistol1;

    /// <summary>What every player spawns with.</summary>
    public const WeaponId Loadout = WeaponId.Pistol1;

    private static readonly WeaponDefinition[] All =
    {
        // Imported at 1.3 times a real pistol, as the mannequin's hands are that much larger than real ones.
        new(
            WeaponId.Pistol1,
            Texts.Pistol,
            WeaponFamily.Pistol,
            ModelPaths.Pistol1,
            length: 0.286f,
            standInColor: new Color(0.1f, 1f, 0.9f),
            shotSound: SoundId.Pistol1Shot,
            reloadSound: SoundId.Pistol1Reload,
            new WeaponStats(
                magazine: 12,
                shotTime: 0.15,
                reloadTime: 1.4,
                range: 200f,
                scopeZoom: 1.4f,
                headDamage: 50,
                chestDamage: 25,
                handsDamage: 15,
                legsDamage: 20)),
    };

    public static ReadOnlySpan<WeaponDefinition> Definitions => All;

    public static WeaponDefinition Of(WeaponId id) => All[(int)id];

    public static WeaponStats Stats(WeaponId id) => All[(int)id].Stats;

    /// <summary>Once, before any tick: each weapon's tuning, if the resource has one for it.</summary>
    public static void Apply(WeaponTuning tuning)
    {
        foreach (var weapon in tuning.Weapons)
        {
            if ((int)weapon.Weapon < All.Length)
            {
                Stats(weapon.Weapon).Apply(weapon);
            }
        }
    }
}
