using Game.Movement;
using Game.Physics;
using Game.Simulation;

using System;

namespace Game.Combat.Spawning;

/// <summary>
/// Picks the spawn farthest from the nearest living enemy, never the one the player last spawned at (unless the map
/// has no other). Spawns as far from the nearest go to the one farthest from all enemies together; ties left go to
/// the match's random.
/// </summary>
public static class SpawnPicker
{
    /// <summary>The player has not spawned yet: every spawn is allowed.</summary>
    public const int NoSpawn = -1;

    /// <summary>Spawns this close in (squared) distance count as a tie.</summary>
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
        var bestNearest = 0f;
        var bestTotal = 0f;
        var ties = 0;
        for (var i = 0; i < spawns.Length; i++)
        {
            if (i == skipped || IsBlocked(spawns[i], players, spawningEntityId))
            {
                continue;
            }

            MeasureEnemies(spawns[i], players, spawningEntityId, out var nearest, out var total);
            var order = best < 0 ? 1 : Compare(nearest, total, bestNearest, bestTotal);
            if (order > 0)
            {
                best = i;
                bestNearest = nearest;
                bestTotal = total;
                ties = 1;
            }
            else if (order == 0)
            {
                // Reservoir pick: each tied spawn ends up chosen with equal chance.
                ties++;
                best = random.NextInt(0, ties) == 0 ? i : best;
            }
        }

        return best;
    }

    /// <summary>Positive if the first spawn is farther from enemies, by nearest then total distance.</summary>
    private static int Compare(float nearest, float total, float otherNearest, float otherTotal)
    {
        if (MathF.Abs(nearest - otherNearest) > TieTolerance)
        {
            return nearest > otherNearest ? 1 : -1;
        }

        if (MathF.Abs(total - otherTotal) > TieTolerance)
        {
            return total > otherTotal ? 1 : -1;
        }

        return 0;
    }

    /// <summary>
    /// Squared distance to the nearest living enemy (<see cref="float.MaxValue"/> with none) and the sum of the
    /// distances to all of them.
    /// </summary>
    private static void MeasureEnemies(
        in SpawnPoint spawn,
        ReadOnlySpan<PlayerState> players,
        int spawningEntityId,
        out float nearest,
        out float total)
    {
        nearest = float.MaxValue;
        total = 0f;
        for (var i = 0; i < players.Length; i++)
        {
            if (players[i].IsAlive && players[i].EntityId != spawningEntityId)
            {
                var distanceSquared = spawn.Feet.DistanceSquaredTo(players[i].Position);
                nearest = MathF.Min(nearest, distanceSquared);
                total += MathF.Sqrt(distanceSquared);
            }
        }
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
