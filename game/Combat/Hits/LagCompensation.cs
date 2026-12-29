using Game.Client;
using Game.Simulation;

using System;

namespace Game.Combat.Hits;

/// <summary>
/// How far back the server rewinds other players to judge an attack. The client reports its view
/// delay with each input; the server takes it only near its own estimate.
/// </summary>
public static class LagCompensation
{
    /// <summary>200 ms. Longer delays rewind this far, no further.</summary>
    public const int MaxRewindTicks = (int)(0.2 * SimulationRate.TicksPerSecond + 0.5);

    /// <summary>How far a claim may stray from the estimate: render clock catch-up plus a frame.</summary>
    private const int ToleranceTicks = SimulationRate.TicksPerSnapshot * 2;

    public static readonly ushort MaxViewDelay = MaxRewindTicks * PlayerInput.ViewDelayStepsPerTick;

    /// <summary>
    /// The server's estimate of a client's view delay from the newest snapshot it had when it sent
    /// input <paramref name="inputTick"/>: the client draws others that snapshot minus the
    /// interpolation delay.
    /// </summary>
    public static double EstimateViewDelayTicks(long inputTick, long newestSnapshotTick) =>
        inputTick - newestSnapshotTick + SnapshotHistory.InterpolationDelayTicks;

    public static ViewDelayRefusal WhyRefused(ushort claimed, double estimateTicks)
    {
        if (claimed > MaxViewDelay)
        {
            return ViewDelayRefusal.TooOld;
        }

        var claimedTicks = claimed / (double)PlayerInput.ViewDelayStepsPerTick;
        return Math.Abs(claimedTicks - estimateTicks) > ToleranceTicks
            ? ViewDelayRefusal.FarFromEstimate
            : ViewDelayRefusal.None;
    }

    public static bool CanUse(ushort claimed, double estimateTicks) =>
        WhyRefused(claimed, estimateTicks) == ViewDelayRefusal.None;

    /// <summary>The claim if it holds, else the estimate within the rewind limit.</summary>
    public static ushort Validate(ushort claimed, double estimateTicks)
    {
        if (CanUse(claimed, estimateTicks))
        {
            return claimed;
        }

        var steps = Math.Round(estimateTicks * PlayerInput.ViewDelayStepsPerTick);
        return (ushort)Math.Clamp(steps, 0, MaxViewDelay);
    }
}
