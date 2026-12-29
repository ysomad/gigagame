using Game.Combat.Pickups;
using Game.Combat.Weapons;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Maps;

/// <summary>
/// Reads a map's weapon pickups: <see cref="Marker3D"/> children named <c>Pickup</c> and a <see cref="WeaponId"/>,
/// optionally <c>_</c> and anything after (<c>PickupShotgun1</c>, <c>PickupShotgun1_B</c>), on the ground.
/// Server and client read the same list, in name order: snapshots name pickups by their index in it.
/// </summary>
public static class MapPickups
{
    private const string Prefix = "Pickup";
    private const char SuffixSeparator = '_';

    public static WeaponPickup[] Read(Node map)
    {
        var markers = new List<Marker3D>();
        foreach (var child in map.GetChildren())
        {
            if (child is Marker3D marker && marker.Name.ToString().StartsWith(Prefix, StringComparison.Ordinal))
            {
                markers.Add(marker);
            }
        }

        if (markers.Count > PickupRules.MaxPickups)
        {
            throw new InvalidOperationException($"{map.Name} has more than {PickupRules.MaxPickups} pickups.");
        }

        markers.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        var pickups = new WeaponPickup[markers.Count];
        for (var i = 0; i < pickups.Length; i++)
        {
            pickups[i] = new WeaponPickup(markers[i].Position, WeaponOf(markers[i].Name));
        }

        return pickups;
    }

    private static WeaponId WeaponOf(string markerName)
    {
        var name = markerName[Prefix.Length..];
        var suffix = name.IndexOf(SuffixSeparator);
        name = suffix >= 0 ? name[..suffix] : name;
        if (!Enum.TryParse<WeaponId>(name, out var weapon) || !Enum.IsDefined(weapon))
        {
            throw new InvalidOperationException($"Pickup marker {markerName} names no weapon.");
        }

        return weapon;
    }
}
