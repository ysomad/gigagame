using Game.Client;

using NUnit.Framework;

namespace Game.Tests.Client;

public class ClockSyncTests
{
    [Test]
    public void FirstReportJumpsStraightToTarget()
    {
        var clock = new ClockSync();

        Assert.That(clock.OnSlack(-10), Is.EqualTo(ClockSync.TargetSlackTicks + 10));
    }

    [Test]
    public void SmallErrorsNudgeTimeScale()
    {
        var clock = Synced();

        clock.OnSlack(ClockSync.TargetSlackTicks - ClockSync.SlackToleranceTicks - 1);
        Assert.That(clock.TimeScale, Is.EqualTo(ClockSync.FasterScale));

        clock.OnSlack(ClockSync.TargetSlackTicks + ClockSync.SlackToleranceTicks + 1);
        Assert.That(clock.TimeScale, Is.EqualTo(ClockSync.SlowerScale));

        clock.OnSlack(ClockSync.TargetSlackTicks);
        Assert.That(clock.TimeScale, Is.EqualTo(1.0));
    }

    [Test]
    public void ReportsInFlightAfterJumpAreIgnored()
    {
        var clock = new ClockSync();
        clock.OnSlack(-30);

        Assert.That(clock.OnSlack(-30), Is.Zero);
    }

    [Test]
    public void LargeErrorJumpsAgainAfterSettling()
    {
        var clock = Synced();

        Assert.That(clock.OnSlack(ClockSync.TargetSlackTicks + ClockSync.JumpThresholdTicks + 1), Is.LessThan(0));
    }

    private static ClockSync Synced()
    {
        var clock = new ClockSync();
        clock.OnSlack(ClockSync.TargetSlackTicks);
        return clock;
    }
}
