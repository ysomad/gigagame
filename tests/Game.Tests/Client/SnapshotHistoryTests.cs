using Game.Client;
using Game.Simulation;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Client;

public class SnapshotHistoryTests
{
    private const int OwnId = 1;
    private const int OtherId = 2;

    [Test]
    public void InterpolatesBetweenSnapshotsAndSkipsOwnPlayer()
    {
        var history = new SnapshotHistory();
        Add(history, 100, 0f);
        Add(history, 102, 2f);
        var output = new PlayerState[MatchLimits.MaxPlayers];
        while (history.RenderTick <= 100)
        {
            history.OnTick();
        }

        var count = history.Interpolate(0f, OwnId, output);

        Assert.That(count, Is.EqualTo(1));
        Assert.That(output[0].EntityId, Is.EqualTo(OtherId));
        Assert.That(output[0].Position.X, Is.EqualTo((float)(history.RenderTick - 100)).Within(1e-4f));
    }

    [Test]
    public void RenderClockNeverMovesBackwards()
    {
        var history = new SnapshotHistory();
        var previous = double.MinValue;
        for (long tick = 2; tick < 400; tick += SimulationRate.TicksPerSnapshot)
        {
            // A burst of late snapshots, then a gap: the clock must only slow down, never rewind.
            if (tick % 64 < 16)
            {
                continue;
            }

            Add(history, tick, tick);
            for (var i = 0; i < SimulationRate.TicksPerSnapshot; i++)
            {
                history.OnTick();
                Assert.That(history.RenderTick, Is.GreaterThanOrEqualTo(previous));
                previous = history.RenderTick;
            }
        }
    }

    [Test]
    public void OlderSnapshotIsIgnored()
    {
        var history = new SnapshotHistory();
        Add(history, 100, 0f);
        Add(history, 98, 5f);

        Assert.That(history.NewestTick, Is.EqualTo(100));
    }

    private static void Add(SnapshotHistory history, long tick, float otherX)
    {
        var players = new[]
        {
            new PlayerState { EntityId = OwnId },
            new PlayerState { EntityId = OtherId, Position = new Vector3(otherX, 0f, 0f) },
        };
        history.Add(tick, players);
    }
}
