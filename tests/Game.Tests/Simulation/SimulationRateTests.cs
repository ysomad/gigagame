using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Simulation;

public class SimulationRateTests
{
    [Test]
    public void SnapshotRateIsTickRateOverTicksPerSnapshot()
    {
        Assert.That(
            SimulationRate.SnapshotsPerSecond,
            Is.EqualTo(SimulationRate.TicksPerSecond / SimulationRate.TicksPerSnapshot));
        Assert.That(SimulationRate.TicksPerSecond % SimulationRate.TicksPerSnapshot, Is.Zero);
    }

    [Test]
    public void EverySecondTickIsSnapshotTick()
    {
        var snapshotTicks = 0;
        for (long tick = 0; tick < SimulationRate.TicksPerSecond; tick++)
        {
            if (SimulationRate.IsSnapshotTick(tick))
            {
                snapshotTicks++;
            }
        }

        Assert.That(snapshotTicks, Is.EqualTo(SimulationRate.SnapshotsPerSecond));
        Assert.That(SimulationRate.IsSnapshotTick(0), Is.True);
        Assert.That(SimulationRate.IsSnapshotTick(1), Is.False);
    }
}
