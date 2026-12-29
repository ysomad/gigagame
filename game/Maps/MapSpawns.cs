using Game.Combat;
using Game.Combat.Spawning;
using Game.Simulation;
using Game.Simulation.Packing;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Maps;

/// <summary>
/// Reads a map's spawn points: <see cref="Marker3D"/> children named <c>Spawn*</c>, each turned to face the map's
/// center, its scene's origin (<see cref="SpawnPoint.FaceCenter"/>), so a marker's own rotation only matters for one
/// at the center. Maps are built around their origin.
/// </summary>
public static class MapSpawns
{
    private const string Prefix = "Spawn";

    /// <summary>In name order, so every server reads the same list.</summary>
    public static SpawnPoint[] Read(Node map)
    {
        var markers = new List<Marker3D>();
        foreach (var child in map.GetChildren())
        {
            if (child is Marker3D marker && marker.Name.ToString().StartsWith(Prefix, StringComparison.Ordinal))
            {
                markers.Add(marker);
            }
        }

        markers.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        var spawns = new SpawnPoint[markers.Count];
        for (var i = 0; i < spawns.Length; i++)
        {
            var transform = markers[i].Transform;
            var yaw = YawAngle.FromRadians(transform.Basis.GetEuler().Y);
            spawns[i] = new SpawnPoint(transform.Origin, yaw);
        }

        if (spawns.Length == 0)
        {
            throw new InvalidOperationException($"{map.Name} has no {Prefix}* markers.");
        }

        SpawnPoint.FaceCenter(spawns, Vector3.Zero);
        return spawns;
    }
}
