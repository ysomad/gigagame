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
    public void PicksTheSpawnFarthestFromLivingEnemies()
    {
        var players = new[] { Player(1, new Vector3(-9f, 0f, 0f)), Player(2, new Vector3(1f, 0f, 0f)) };

        Assert.That(SpawnPicker.Pick(Spawns, players, 3, SpawnPicker.NoSpawn, new SeededRandom(1)), Is.EqualTo(2));
    }

    [Test]
    public void AsFarFromTheNearestGoesToTheSpawnFarthestFromAllEnemies()
    {
        // Every spawn is 10 from the enemy at the origin; spawn 2 is also farthest from the one at -Z.
        var spawns = new SpawnPoint[]
        {
            new(new Vector3(-10f, 0f, 0f), 0),
            new(new Vector3(10f, 0f, 0f), 0),
            new(new Vector3(0f, 0f, 10f), 0),
        };
        var players = new[] { Player(1, Vector3.Zero), Player(2, new Vector3(0f, 0f, -20f)) };
        var random = new SeededRandom(1);
        for (var i = 0; i < 100; i++)
        {
            Assert.That(SpawnPicker.Pick(spawns, players, 3, SpawnPicker.NoSpawn, random), Is.EqualTo(2));
        }
    }

    [Test]
    public void DeadPlayersAndTheSpawnerDoNotCount()
    {
        var dead = Player(1, new Vector3(10f, 0f, 0f));
        dead.LifeState = LifeState.Dead;
        var players = new[] { dead, Player(2, new Vector3(-10f, 0f, 0f)), Player(3, new Vector3(9f, 0f, 0f)) };

        Assert.That(SpawnPicker.Pick(Spawns, players, 3, SpawnPicker.NoSpawn, new SeededRandom(1)), Is.EqualTo(2));
    }

    [Test]
    public void ASpawnBlockedByAHullIsSkipped()
    {
        // Spawn 0 is farthest from the enemy at +10 but someone stands on it.
        var players = new[] { Player(1, new Vector3(10f, 0f, 0f)), Player(2, new Vector3(-10.3f, 0f, 0f)) };
        players[1].LifeState = LifeState.Alive;

        var picked = SpawnPicker.Pick(Spawns, players, 3, SpawnPicker.NoSpawn, new SeededRandom(1));

        Assert.That(picked, Is.Not.EqualTo(0));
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
        // Spawn 2 is farthest from the enemy, but the player just came in there.
        var players = new[] { Player(1, new Vector3(-10f, 0f, 0f)) };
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
    public void TiesAreBrokenByTheMatchRandomEvenly()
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
