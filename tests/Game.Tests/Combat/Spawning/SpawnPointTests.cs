using Game.Combat;
using Game.Combat.Spawning;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat.Spawning;

public class SpawnPointTests
{
    [Test]
    public void FaceCenterTurnsEverySpawnToTheAverageOfTheSpawns()
    {
        var spawns = new SpawnPoint[]
        {
            new(new Vector3(5f, 0f, 20f), 999),
            new(new Vector3(5f, 0f, 0f), 999),
            new(new Vector3(15f, 4f, 10f), 999),
            new(new Vector3(-5f, 0f, 10f), 999),
        };

        SpawnPoint.FaceCenter(spawns);

        Assert.That(spawns[0].Yaw, Is.Zero, "+Z of center faces -Z");
        Assert.That(spawns[1].Yaw, Is.EqualTo(32768), "-Z of center faces +Z");
        Assert.That(spawns[2].Yaw, Is.EqualTo(16384), "+X of center faces -X, height ignored");
        Assert.That(spawns[3].Yaw, Is.EqualTo(49152), "-X of center faces +X");
        Assert.That(spawns[2].Feet, Is.EqualTo(new Vector3(15f, 4f, 10f)));
    }

    [Test]
    public void ASpawnAtTheCenterKeepsItsYaw()
    {
        var spawns = new SpawnPoint[]
        {
            new(new Vector3(-10f, 0f, 0f), 0),
            new(new Vector3(0f, 2f, 0f), 1234),
            new(new Vector3(10f, 0f, 0f), 0),
        };

        SpawnPoint.FaceCenter(spawns);

        Assert.That(spawns[1].Yaw, Is.EqualTo(1234));
    }
}
