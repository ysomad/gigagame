using System;

using Game.Combat.Weapons.Guns.AssaultRifle1;
using Game.Combat.Weapons.Guns.AssaultRifle2;
using Game.Combat.Weapons.Guns.Bullpup1;
using Game.Combat.Weapons.Guns.Pistol1;
using Game.Combat.Weapons.Guns.Revolver1;
using Game.Combat.Weapons.Guns.RocketLauncher1;
using Game.Combat.Weapons.Guns.Shotgun1;
using Game.Combat.Weapons.Guns.SniperRifle1;

namespace Game.Combat.Weapons;

/// <summary>
/// The one place weapons are listed: one entry per <see cref="WeaponId"/>, in its order. A new weapon is an id,
/// a class in <c>Guns/</c> holding everything it is (stats, model, sounds, kill icon), listed here, and for its
/// look a scene; its tuning entry is made in the inspector. Models are the first of each kind in Quaternius's
/// Ultimate Gun Pack.
/// </summary>
public static class WeaponCatalog
{
    /// <summary>Sent in snapshots: the largest magazine of any weapon. A change is a protocol change.</summary>
    public const int MaxMagazine = 35;

    /// <summary>The last id, for sending ids in range.</summary>
    public const WeaponId LastId = WeaponId.RocketLauncher1;

    /// <summary>What every player spawns with; the rest are picked up off the map.</summary>
    public const WeaponId Loadout = WeaponId.Pistol1;

    // Each gun's class holds all of it: model, sounds, kill icon and stats. Pistol and revolver are imported at about
    // 1.3 times real size, as the mannequin's hands are large and a real-size handgun reads too small on screen; long
    // guns at real size.
    private static readonly WeaponDefinition[] All =
    [
        Pistol1.Definition,
        Revolver1.Definition,
        AssaultRifle1.Definition,
        AssaultRifle2.Definition,
        Bullpup1.Definition,
        Shotgun1.Definition,
        SniperRifle1.Definition,
        RocketLauncher1.Definition,
    ];

    public static ReadOnlySpan<WeaponDefinition> Definitions => All;

    public static WeaponDefinition Of(WeaponId id) => All[(int)id];

    public static WeaponStats Stats(WeaponId id) => All[(int)id].Stats;

    public static WeaponSlot SlotOf(WeaponId id) => All[(int)id].Slot;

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
