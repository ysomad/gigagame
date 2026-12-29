using Game.Combat;
using Game.Combat.Spawning;
using Game.Simulation;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat.Spawning;

public class SpawnPickerTests
{
    private static readonly SpawnPoint[] Spawns =
    {
        new(new Vector3(-10f, 0f, 0f), 0),
        new(new Vector3(0f, 0f, 0f), 0),
        new(new Vector3(10f, 0f, 0f), 0),
    };

    [Test]
    public void NearbyEnemiesDoNotSteerThePick()
    {
        var players = new[] { Player(1, new Vector3(-9f, 0f, 3f)), Player(2, new Vector3(1f, 0f, 3f)) };
        var counts = new int[Spawns.Length];
        var random = new SeededRandom(7);
        for (var i = 0; i < 3000; i++)
        {
            counts[SpawnPicker.Pick(Spawns, players, 3, SpawnPicker.NoSpawn, random)]++;
        }

        foreach (var count in counts)
        {
            Assert.That(count, Is.InRange(850, 1150), "as likely next to an enemy as far from one");
        }
    }

    [Test]
    public void TheDeadAndTheSpawnerBlockNoSpawn()
    {
        var dead = Player(1, Spawns[0].Feet);
        dead.LifeState = LifeState.Dead;
        var players = new[] { dead, Player(2, Spawns[1].Feet), Player(3, Spawns[2].Feet) };
        var random = new SeededRandom(1);
        var seen = new bool[Spawns.Length];
        for (var i = 0; i < 100; i++)
        {
            seen[SpawnPicker.Pick(Spawns, players, 3, SpawnPicker.NoSpawn, random)] = true;
        }

        Assert.That(seen, Is.EqualTo(new[] { true, false, true }), "only the living other on spawn 1 blocks it");
    }

    [Test]
    public void ASpawnBlockedByAHullIsSkipped()
    {
        var players = new[] { Player(1, new Vector3(-10.3f, 0f, 0f)) };
        var random = new SeededRandom(1);
        for (var i = 0; i < 100; i++)
        {
            Assert.That(SpawnPicker.Pick(Spawns, players, 3, SpawnPicker.NoSpawn, random), Is.Not.Zero);
        }
    }

    [Test]
    public void EveryBlockedSpawnGivesNone()
    {
        var players = new PlayerState[Spawns.Length];
        for (var i = 0; i < Spawns.Length; i++)
        {
            players[i] = Player(i + 1, Spawns[i].Feet);
        }

        Assert.That(SpawnPicker.Pick(Spawns, players, 9, SpawnPicker.NoSpawn, new SeededRandom(1)), Is.EqualTo(-1));
    }

    [Test]
    public void TheLastSpawnIsNeverPickedAgain()
    {
        // Spawn 0 is blocked and the player just came in at 2: only 1 is left.
        var players = new[] { Player(1, Spawns[0].Feet) };
        var random = new SeededRandom(1);
        for (var i = 0; i < 100; i++)
        {
            Assert.That(SpawnPicker.Pick(Spawns, players, 3, lastSpawn: 2, random), Is.EqualTo(1));
            Assert.That(SpawnPicker.Pick(Spawns, default, 3, lastSpawn: i % 3, random), Is.Not.EqualTo(i % 3));
        }
    }

    [Test]
    public void TheOnlySpawnIsReused()
    {
        var single = new[] { Spawns[0] };

        Assert.That(SpawnPicker.Pick(single, default, 3, lastSpawn: 0, new SeededRandom(1)), Is.Zero);
    }

    [Test]
    public void EveryAllowedSpawnIsAsLikely()
    {
        var counts = new int[Spawns.Length];
        var random = new SeededRandom(42);
        for (var i = 0; i < 3000; i++)
        {
            counts[SpawnPicker.Pick(Spawns, default, 1, SpawnPicker.NoSpawn, random)]++;
        }

        foreach (var count in counts)
        {
            Assert.That(count, Is.InRange(850, 1150));
        }
    }

    private static PlayerState Player(int entityId, Vector3 feet) =>
        new() { EntityId = entityId, Position = feet, LifeState = LifeState.Alive };
}
