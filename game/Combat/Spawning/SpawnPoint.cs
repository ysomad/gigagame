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
    /// The facing of the spawn nearest <paramref name="feet"/>, or <paramref name="fallback"/> without spawns. The
    /// client turns a new life with it: the server's spawn facing is replaced by the old look's input the same tick.
    /// </summary>
    public static ushort YawNearest(ReadOnlySpan<SpawnPoint> spawns, Vector3 feet, ushort fallback)
    {
        var yaw = fallback;
        var best = float.MaxValue;
        for (var i = 0; i < spawns.Length; i++)
        {
            var distance = spawns[i].Feet.DistanceSquaredTo(feet);
            if (distance < best)
            {
                best = distance;
                yaw = spawns[i].Yaw;
            }
        }

        return yaw;
    }

    /// <summary>Turns every spawn to face <paramref name="center"/>, the map's center, seen from above.</summary>
    public static void FaceCenter(Span<SpawnPoint> spawns, Vector3 center)
    {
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
