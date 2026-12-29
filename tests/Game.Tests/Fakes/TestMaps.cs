using Game.Combat;
using Game.Combat.Spawning;
using Game.Physics;
using Game.Simulation;

using Godot;

namespace Game.Tests.Fakes;

/// <summary>Maps for tests, built from axis-aligned boxes. Floor top is at y = 0.</summary>
public static class TestMaps
{
    /// <summary>The name the test server sends in its welcome.</summary>
    public const string ArenaName = "TestArena";

    public const float ArenaHalfSize = 32f;
    public const float WallHeight = 6f;
    public const float StairRise = 0.3f;
    public const float StairDepth = 0.5f;
    public const int StairCount = 6;
    public static readonly Vector3 StairsStart = new(-12f, 0f, 0f);

    /// <summary>The fence's bottom edge: a low hull fits under, a standing one does not.</summary>
    public const float FenceGap = 1.0f;

    public const float FenceZ = -6f;

    /// <summary>
    /// A low tunnel from <see cref="TunnelStartZ"/> to <see cref="TunnelEndZ"/>, ceiling at
    /// <see cref="TunnelCeiling"/>: a crouch fits, standing does not.
    /// </summary>
    public const float TunnelStartZ = 10f;

    public const float TunnelEndZ = 14f;

    public const float TunnelCeiling = 1.35f;

    /// <summary>A row of spawns across the arena, a little above the floor so a hull starts clear.</summary>
    public static SpawnPoint[] ArenaSpawns()
    {
        var spawns = new SpawnPoint[MatchLimits.MaxPlayers];
        for (var i = 0; i < spawns.Length; i++)
        {
            spawns[i] = new SpawnPoint(new Vector3((i - spawns.Length / 2) * 2f, 0.1f, 8f), 0);
        }

        return spawns;
    }

    public static AnalyticPhysicsWorld Floor()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(0f, -0.5f, 0f), new Vector3(ArenaHalfSize, 0.5f, ArenaHalfSize));
        return world;
    }

    /// <summary>Floor, four walls, and stairs climbing towards -Z from <see cref="StairsStart"/>.</summary>
    public static AnalyticPhysicsWorld Arena()
    {
        var world = Floor();
        var wallHalf = new Vector3(ArenaHalfSize, WallHeight / 2f, 0.5f);
        world.AddBox(new Vector3(0f, WallHeight / 2f, -ArenaHalfSize - 0.5f), wallHalf);
        world.AddBox(new Vector3(0f, WallHeight / 2f, ArenaHalfSize + 0.5f), wallHalf);
        var sideHalf = new Vector3(0.5f, WallHeight / 2f, ArenaHalfSize);
        world.AddBox(new Vector3(-ArenaHalfSize - 0.5f, WallHeight / 2f, 0f), sideHalf);
        world.AddBox(new Vector3(ArenaHalfSize + 0.5f, WallHeight / 2f, 0f), sideHalf);
        for (var i = 0; i < StairCount; i++)
        {
            var height = StairRise * (i + 1);
            var center = StairsStart + new Vector3(0f, height / 2f, -i * StairDepth - StairDepth / 2f);
            world.AddBox(center, new Vector3(2f, height / 2f, StairDepth / 2f));
        }

        return world;
    }

    /// <summary>
    /// Floor with a fence across -Z at <see cref="FenceZ"/> (open below <see cref="FenceGap"/>), and a
    /// low tunnel roof across +Z.
    /// </summary>
    public static AnalyticPhysicsWorld Obstacles()
    {
        var world = Floor();
        world.AddBox(new Vector3(0f, FenceGap + 1f, FenceZ), new Vector3(ArenaHalfSize, 1f, 0.1f));
        var tunnelHalfLength = (TunnelEndZ - TunnelStartZ) / 2f;
        world.AddBox(
            new Vector3(0f, TunnelCeiling + 0.5f, TunnelStartZ + tunnelHalfLength),
            new Vector3(ArenaHalfSize, 0.5f, tunnelHalfLength));
        return world;
    }
}
