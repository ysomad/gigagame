using Game.Simulation;
using Game.Simulation.Packing;

using System;

using Godot;

namespace Game.Combat.Spawning;

/// <summary>A place a player can appear: feet position and facing.</summary>
public readonly struct SpawnPoint
{
    /// <summary>Closer than this to the center horizontally, a spawn keeps its yaw.</summary>
    private const float CenterTolerance = 0.01f;

    public SpawnPoint(Vector3 feet, ushort yaw)
    {
        Feet = feet;
        Yaw = yaw;
    }

    public Vector3 Feet { get; }

    public ushort Yaw { get; }

    /// <summary>
    /// Turns every spawn to face the map's center: the average of the spawns' feet, seen from above.
    /// </summary>
    public static void FaceCenter(Span<SpawnPoint> spawns)
    {
        if (spawns.IsEmpty)
        {
            return;
        }

        var center = Vector3.Zero;
        for (var i = 0; i < spawns.Length; i++)
        {
            center += spawns[i].Feet;
        }

        center /= spawns.Length;
        for (var i = 0; i < spawns.Length; i++)
        {
            var toCenter = center - spawns[i].Feet;
            toCenter.Y = 0f;
            if (toCenter.LengthSquared() > CenterTolerance * CenterTolerance)
            {
                spawns[i] = new SpawnPoint(spawns[i].Feet, YawAngle.Toward(toCenter));
            }
        }
    }
}
