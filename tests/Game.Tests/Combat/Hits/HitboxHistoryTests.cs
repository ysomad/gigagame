using Game.Client;
using Game.Combat;
using Game.Combat.Hits;
using Game.Simulation;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat.Hits;

public class HitboxHistoryTests
{
    [Test]
    public void RewindBuildsTheSamePoseAsTheClientDraws()
    {
        // The server records every tick; the client gets every snapshot tick. At any draw time both
        // must give the same player.
        var history = new HitboxHistory(1);
        var snapshots = new SnapshotHistory();
        for (long tick = 1; tick <= 40; tick++)
        {
            var state = Moving(tick);
            history.Record(0, tick, state);
            if (SimulationRate.IsSnapshotTick(tick))
            {
                snapshots.Add(tick, new[] { state });
            }
        }

        var drawn = new PlayerState[MatchLimits.MaxPlayers];
        for (var i = 0; i < 6; i++)
        {
            snapshots.OnTick();
            var fraction = i * 0.15f;
            snapshots.Interpolate(fraction, 0, drawn);
            var time = snapshots.DrawTime(fraction);

            Assert.That(history.TrySample(0, time, out var rewound), Is.True);
            Assert.That(rewound, Is.EqualTo(drawn[0]), $"time {time}");
        }
    }

    [Test]
    public void NeverBlendsAcrossARespawn()
    {
        var history = new HitboxHistory(1);
        var before = Moving(10);
        var after = Moving(12);
        after.Position = new Vector3(50f, 0f, 50f);
        after.SpawnSerial = (byte)(before.SpawnSerial + 1);
        history.Record(0, 10, before);
        history.Record(0, 12, after);

        history.TrySample(0, 11, out var rewound);

        Assert.That(rewound.Position, Is.EqualTo(after.Position));
    }

    [Test]
    public void AMissingSideFallsBackToTheOther()
    {
        var history = new HitboxHistory(1);
        history.Record(0, 10, Moving(10));

        Assert.That(history.TrySample(0, 11, out var rewound), Is.True);
        Assert.That(rewound.Position, Is.EqualTo(Moving(10).Position));
        Assert.That(history.TrySample(0, 30, out _), Is.False);
    }

    [Test]
    public void HoldsTheWholeRewindWindow()
    {
        var history = new HitboxHistory(1);
        for (long tick = 1; tick <= 200; tick++)
        {
            history.Record(0, tick, Moving(tick));
        }

        Assert.That(history.TrySample(0, 200 - LagCompensation.MaxRewindTicks - 0.5, out var oldest), Is.True);
        var expected = Moving(200 - LagCompensation.MaxRewindTicks).Position.X - 0.05f;
        Assert.That(oldest.Position.X, Is.EqualTo(expected).Within(1e-4f));
    }

    private static PlayerState Moving(long tick) => new()
    {
        EntityId = 5,
        Position = new Vector3(tick * 0.1f, 0f, -tick * 0.05f),
        Velocity = new Vector3(12.8f, 0f, -6.4f),
        Yaw = (ushort)(tick * 300),
        SpawnSerial = 3,
    };
}
