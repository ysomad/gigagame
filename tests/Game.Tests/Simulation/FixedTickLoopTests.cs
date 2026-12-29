using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Simulation;

public class FixedTickLoopTests
{
    private const double FrameSeconds = 1.0 / 60;

    [Test]
    public void LongFrameIsCappedAndBacklogDropped()
    {
        var loop = new FixedTickLoop();

        Assert.That(loop.Advance(5.0), Is.EqualTo(FixedTickLoop.MaxCatchUpTicks));
        Assert.That(loop.Advance(0), Is.Zero);
    }

    [Test]
    public void DoesNotDriftOverTenMinutes()
    {
        var loop = new FixedTickLoop();
        const int seconds = 600;
        long ticks = 0;
        for (var i = 0; i < seconds * 60; i++)
        {
            ticks += loop.Advance(FrameSeconds);
        }

        const long expected = seconds * SimulationRate.TicksPerSecond;
        Assert.That(ticks, Is.InRange(expected - 1, expected));
    }

    [Test]
    public void TimeScaleSpeedsUpTicks()
    {
        var loop = new FixedTickLoop { TimeScale = 2.0 };

        Assert.That(loop.Advance(SimulationRate.TickDt), Is.EqualTo(2));
    }
}
