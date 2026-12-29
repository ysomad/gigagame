using Game.Client;
using Game.Combat;
using Game.Combat.Hits;
using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Combat.Hits;

public class LagCompensationTests
{
    private const int Steps = PlayerInput.ViewDelayStepsPerTick;

    [Test]
    public void EstimateIsInputAheadOfTheSnapshotPlusInterpolation()
    {
        Assert.That(
            LagCompensation.EstimateViewDelayTicks(120, 105),
            Is.EqualTo(15 + SnapshotHistory.InterpolationDelayTicks));
    }

    [Test]
    public void AClaimNearTheEstimateIsKept()
    {
        var claimed = (ushort)(20.5 * Steps);

        Assert.That(LagCompensation.WhyRefused(claimed, 19), Is.EqualTo(ViewDelayRefusal.None));
        Assert.That(LagCompensation.Validate(claimed, 19), Is.EqualTo(claimed));
    }

    [Test]
    public void AClaimFarOlderThanTheEstimateFallsBackToIt()
    {
        var claimed = (ushort)(24 * Steps);

        Assert.That(LagCompensation.WhyRefused(claimed, 12), Is.EqualTo(ViewDelayRefusal.FarFromEstimate));
        Assert.That(LagCompensation.Validate(claimed, 12), Is.EqualTo(12 * Steps));
    }

    [Test]
    public void AClaimOfNoDelayWhenTheClientLagsFallsBack()
    {
        // Claiming to see the present (or the future) while far behind: the estimate wins.
        Assert.That(LagCompensation.Validate(0, 18), Is.EqualTo(18 * Steps));
    }

    [Test]
    public void NothingRewindsPastTheLimit()
    {
        var tooOld = (ushort)((LagCompensation.MaxRewindTicks + 1) * Steps);

        var estimate = LagCompensation.MaxRewindTicks + 1;
        Assert.That(LagCompensation.WhyRefused(tooOld, estimate), Is.EqualTo(ViewDelayRefusal.TooOld));
        Assert.That(LagCompensation.Validate(tooOld, 60), Is.EqualTo(LagCompensation.MaxViewDelay));
        Assert.That(LagCompensation.Validate(0, -5), Is.Zero);
    }

    [Test]
    public void MaxRewindIsTwoHundredMilliseconds()
    {
        var milliseconds = LagCompensation.MaxRewindTicks * 1000.0 / SimulationRate.TicksPerSecond;

        Assert.That(milliseconds, Is.EqualTo(200).Within(1000.0 / SimulationRate.TicksPerSecond));
    }
}
