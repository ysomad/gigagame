using Game.Movement;
using Game.Physics;
using Game.Simulation;

using System;

namespace Game.Combat.Spawning;

/// <summary>
/// Picks a spawn at random, by the match's random, each allowed one as likely as the next: never one a living
/// player's hull stands on, never the one the player last spawned at (unless the map has no other).
/// </summary>
public static class SpawnPicker
{
    /// <summary>The player has not spawned yet: every spawn is allowed.</summary>
    public const int NoSpawn = -1;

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
        var picked = -1;
        var allowed = 0;
        for (var i = 0; i < spawns.Length; i++)
        {
            if (i == skipped || IsBlocked(spawns[i], players, spawningEntityId))
            {
                continue;
            }

            // Reservoir pick: each allowed spawn ends up chosen with equal chance, in one pass.
            allowed++;
            picked = random.NextInt(0, allowed) == 0 ? i : picked;
        }

        return picked;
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
