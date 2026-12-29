using Game.Client;
using Game.Net;
using Game.Simulation;
using Game.Tests.Fakes;

using NUnit.Framework;

namespace Game.Tests.Client;

public class NetworkStatsTests
{
    private const double MillisecondsPerTick = SimulationRate.MillisecondsPerTick;

    [Test]
    public void PingIsTheTicksSinceTheServerSawTheInput()
    {
        var stats = new NetworkStats();

        // The server has inputs up to tick 100 + 4; the client is on tick 117: 13 ticks round trip.
        stats.OnSnapshot(100, 4, 117);

        Assert.That(stats.PingMilliseconds, Is.EqualTo(13 * MillisecondsPerTick).Within(1e-9));
        Assert.That(stats.JitterMilliseconds, Is.Zero);
    }

    [Test]
    public void SnapshotsWithoutInputSlackGiveNoPing()
    {
        var stats = new NetworkStats();
        stats.OnSnapshot(100, SnapshotMessage.UnknownSlack, 117);

        Assert.That(stats.PingMilliseconds, Is.Zero);
    }

    [Test]
    public void ChangingPingRaisesJitter()
    {
        var stats = new NetworkStats();
        for (var i = 0; i < 20; i++)
        {
            var serverTick = 100 + i * SimulationRate.TicksPerSnapshot;
            var roundTrip = i % 2 == 0 ? 10 : 14;
            stats.OnSnapshot(serverTick, 4, serverTick + 4 + roundTrip);
        }

        Assert.That(stats.PingMilliseconds, Is.InRange(10 * MillisecondsPerTick, 14 * MillisecondsPerTick));
        Assert.That(stats.JitterMilliseconds, Is.GreaterThan(MillisecondsPerTick));
    }

    [Test]
    public void SamplesAfterAClockJumpAreIgnoredForAWhile()
    {
        var stats = new NetworkStats();
        stats.OnSnapshot(100, 4, 117);
        stats.OnClockJump();
        stats.OnSnapshot(102, 4, 300);

        Assert.That(stats.PingMilliseconds, Is.EqualTo(13 * MillisecondsPerTick).Within(1e-9));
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
            stats.OnSnapshot(tick, SnapshotMessage.UnknownSlack, tick);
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

        // Inputs wait up to a tick on the server and snapshots go out every second tick.
        Assert.That(stats.PingMilliseconds, Is.InRange(95, 100 + 3 * MillisecondsPerTick));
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
