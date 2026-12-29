using Game.Client;
using Game.Net.LinkSim;
using Game.Net.Messages;
using Game.Simulation;
using Game.Tests.Fakes;

using NUnit.Framework;

namespace Game.Tests.Client;

public class NetworkStatsTests
{
    private const double MillisecondsPerTick = SimulationRate.MillisecondsPerTick;

    [Test]
    public void PingIsTheRoundTripLessTheServersHold()
    {
        var stats = new NetworkStats();
        stats.OnInputSent(104, 10.000);

        // The server has inputs up to tick 100 + 4 and held the newest 6 ms: 30 - 6 = 24 ms on the wire.
        stats.OnSnapshot(100, 4, 0.006, 10.030);

        Assert.That(stats.PingMilliseconds, Is.EqualTo(24).Within(1e-9));
        Assert.That(stats.JitterMilliseconds, Is.Zero);
    }

    [Test]
    public void SnapshotsWithoutInputSlackOrHoldGiveNoPing()
    {
        var stats = new NetworkStats();
        stats.OnInputSent(104, 10.0);
        stats.OnSnapshot(100, SnapshotMessage.UnknownSlack, 0.006, 10.03);
        stats.OnSnapshot(102, 2, double.NaN, 10.04);

        Assert.That(stats.PingMilliseconds, Is.Zero);
    }

    [Test]
    public void InputsNeverSentGiveNoPing()
    {
        var stats = new NetworkStats();
        stats.OnInputSent(103, 10.0);
        stats.OnSnapshot(100, 4, 0.006, 10.03);

        Assert.That(stats.PingMilliseconds, Is.Zero);
    }

    [Test]
    public void ChangingPingRaisesJitter()
    {
        var stats = new NetworkStats();
        for (var i = 0; i < 20; i++)
        {
            var serverTick = 100 + i * SimulationRate.TicksPerSnapshot;
            var sent = i * 0.1;
            stats.OnInputSent(serverTick + 4, sent);
            stats.OnSnapshot(serverTick, 4, 0.005, sent + (i % 2 == 0 ? 0.025 : 0.035));
        }

        Assert.That(stats.PingMilliseconds, Is.InRange(20, 30));
        Assert.That(stats.JitterMilliseconds, Is.GreaterThan(1));
    }

    [Test]
    public void SamplesAfterAClockJumpAreIgnoredForAWhile()
    {
        var stats = new NetworkStats();
        stats.OnInputSent(104, 10.0);
        stats.OnSnapshot(100, 4, 0.006, 10.03);
        stats.OnClockJump();
        stats.OnInputSent(106, 10.0);
        stats.OnSnapshot(102, 4, 0, 11.0);

        Assert.That(stats.PingMilliseconds, Is.EqualTo(24).Within(1e-9));
    }

    [Test]
    public void LossCountsSnapshotTicksThatNeverArrived()
    {
        var stats = new NetworkStats();
        var tick = 0L;
        for (var i = 0; i < 50; i++)
        {
            // Every fifth snapshot is skipped: 40 arrive, 10 are missing.
            tick += SimulationRate.TicksPerSnapshot * (i % 5 == 4 ? 2 : 1);
            stats.OnSnapshot(tick, SnapshotMessage.UnknownSlack, double.NaN, 0);
        }

        RunWindow(stats);

        Assert.That(stats.SnapshotLossPercent, Is.EqualTo(10.0 * 100 / 60).Within(1e-9));
    }

    [Test]
    public void CorrectionsAreCountedPerWindowAndTheLastSizeKept()
    {
        var stats = new NetworkStats();
        stats.OnCorrection(0.5f);
        stats.OnCorrection(0.02f);
        RunWindow(stats);

        Assert.That(stats.CorrectionsPerSecond, Is.EqualTo(2));
        Assert.That(stats.LastCorrectionCentimeters, Is.EqualTo(2).Within(1e-4));

        RunWindow(stats);
        Assert.That(stats.CorrectionsPerSecond, Is.Zero);
    }

    [Test]
    public void BaselineNetworkShowsItsPingAndLittleLoss()
    {
        var match = new MatchHarness(1, LinkConditions.FromPing(100, 5, 2f));
        match.SetInput(0, 127, 30, 1000);
        match.RunSeconds(5);

        var stats = match.Client(0).Stats;

        // Network alone: the server's hold is taken out. Here time moves a tick at a time and the lag simulator
        // and the server look once a tick, so packets land up to a tick late each way.
        Assert.That(stats.PingMilliseconds, Is.InRange(95, 100 + 2 * MillisecondsPerTick));
        Assert.That(stats.SnapshotLossPercent, Is.LessThan(10));
    }

    private static void RunWindow(NetworkStats stats)
    {
        for (var i = 0; i < NetworkStats.WindowTicks; i++)
        {
            stats.OnTick();
        }
    }
}
