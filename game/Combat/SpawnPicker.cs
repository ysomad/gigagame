using Game.Movement;
using Game.Physics;
using Game.Simulation;

using System;

namespace Game.Combat;

/// <summary>
/// Picks the spawn farthest from the living enemies, never the one the player last spawned at (unless the map has
/// no other); ties go to the match's random.
/// </summary>
public static class SpawnPicker
{
    /// <summary>The player has not spawned yet: every spawn is allowed.</summary>
    public const int NoSpawn = -1;

    /// <summary>Spawns this close in distance count as a tie.</summary>
    private const float TieTolerance = 0.01f;

    /// <summary>
    /// Index into <paramref name="spawns"/>, or -1 if every allowed spawn is blocked by a living player's hull.
    /// <paramref name="players"/> may include the spawning player's own entity, which is skipped.
    /// <paramref name="lastSpawn"/> is the index the player spawned at last, or <see cref="NoSpawn"/>.
    /// </summary>
    public static int Pick(
        ReadOnlySpan<SpawnPoint> spawns,
        ReadOnlySpan<PlayerState> players,
        int spawningEntityId,
        int lastSpawn,
        SeededRandom random)
    {
        var skipped = spawns.Length > 1 ? lastSpawn : NoSpawn;
        var best = -1;
        var bestDistance = float.MinValue;
        var ties = 0;
        for (var i = 0; i < spawns.Length; i++)
        {
            if (i == skipped || IsBlocked(spawns[i], players, spawningEntityId))
            {
                continue;
            }

            var distance = NearestEnemyDistanceSquared(spawns[i], players, spawningEntityId);
            if (best >= 0 && MathF.Abs(distance - bestDistance) <= TieTolerance)
            {
                // Reservoir pick: each tied spawn ends up chosen with equal chance.
                ties++;
                best = random.NextInt(0, ties) == 0 ? i : best;
            }
            else if (distance > bestDistance)
            {
                best = i;
                bestDistance = distance;
                ties = 1;
            }
        }

        return best;
    }

    private static float NearestEnemyDistanceSquared(
        in SpawnPoint spawn,
        ReadOnlySpan<PlayerState> players,
        int spawningEntityId)
    {
        var nearest = float.MaxValue;
        for (var i = 0; i < players.Length; i++)
        {
            if (players[i].IsAlive && players[i].EntityId != spawningEntityId)
            {
                nearest = MathF.Min(nearest, spawn.Feet.DistanceSquaredTo(players[i].Position));
            }
        }

        return nearest;
    }

    private static bool IsBlocked(in SpawnPoint spawn, ReadOnlySpan<PlayerState> players, int spawningEntityId)
    {
        var spawned = new PlayerHull(spawningEntityId, spawn.Feet, Stance.Standing);
        for (var i = 0; i < players.Length; i++)
        {
            if (!players[i].IsAlive || players[i].EntityId == spawningEntityId)
            {
                continue;
            }

            var other = PlayerHull.Of(players[i]);
            if (BoxMath.Overlaps(spawned.Min, spawned.Max, other.Min, other.Max))
            {
                return true;
            }
        }

        return false;
    }
}
