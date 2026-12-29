using Game.Net;
using Game.Simulation;

using System;

namespace Game.Client;

/// <summary>
/// Connection quality as the client sees it: ping, jitter, snapshot loss and corrections. Fed by
/// <see cref="ClientSession"/>; for debugging only, it decides nothing. Allocation-free.
/// </summary>
public sealed class NetworkStats
{
    public const int WindowTicks = SimulationRate.TicksPerSecond;

    /// <summary>Weight of a new ping sample: smooths over roughly the last 10 snapshots.</summary>
    private const double Smoothing = 0.1;

    private long _newestSnapshotTick = long.MinValue;
    private bool _hasPing;
    private int _settleTicksLeft;
    private int _windowTicks;
    private int _receivedInWindow;
    private int _missedInWindow;
    private int _correctionsInWindow;

    /// <summary>Round trip: from sending an input until a snapshot shows the server has it.</summary>
    public double PingMilliseconds { get; private set; }

    /// <summary>Smoothed change between consecutive ping samples.</summary>
    public double JitterMilliseconds { get; private set; }

    /// <summary>Snapshots that never arrived (or arrived too late) in the last full window, 0 to 100.</summary>
    public double SnapshotLossPercent { get; private set; }

    /// <summary>Corrections in the last full window.</summary>
    public int CorrectionsPerSecond { get; private set; }

    /// <summary>How far the newest correction moved the predicted player.</summary>
    public double LastCorrectionCentimeters { get; private set; }

    public void OnTick()
    {
        if (_settleTicksLeft > 0)
        {
            _settleTicksLeft--;
        }

        if (++_windowTicks < WindowTicks)
        {
            return;
        }

        var expected = _receivedInWindow + _missedInWindow;
        SnapshotLossPercent = expected == 0 ? 0 : _missedInWindow * 100.0 / expected;
        CorrectionsPerSecond = _correctionsInWindow;
        _windowTicks = 0;
        _receivedInWindow = 0;
        _missedInWindow = 0;
        _correctionsInWindow = 0;
    }

    /// <summary>
    /// A snapshot newer than any before. The server has inputs up to <c>serverTick + inputSlack</c>; the
    /// client sent that input on that same client tick, so the ticks since then are the round trip.
    /// </summary>
    public void OnSnapshot(long serverTick, int inputSlack, long clientTick)
    {
        if (_newestSnapshotTick != long.MinValue)
        {
            var missed = (serverTick - _newestSnapshotTick) / SimulationRate.TicksPerSnapshot - 1;
            _missedInWindow += (int)Math.Max(missed, 0);
        }

        _newestSnapshotTick = serverTick;
        _receivedInWindow++;
        if (inputSlack == SnapshotMessage.UnknownSlack || _settleTicksLeft > 0)
        {
            return;
        }

        var roundTripTicks = clientTick - (serverTick + inputSlack);
        if (roundTripTicks >= 0)
        {
            AddPingSample(roundTripTicks * SimulationRate.MillisecondsPerTick);
        }
    }

    public void OnCorrection(float distanceMeters)
    {
        _correctionsInWindow++;
        LastCorrectionCentimeters = distanceMeters * 100.0;
    }

    public void OnClockJump()
    {
        // Samples in flight still use the old numbering.
        _settleTicksLeft = ClockSync.JumpSettleTicks;
    }

    private void AddPingSample(double milliseconds)
    {
        if (!_hasPing)
        {
            _hasPing = true;
            PingMilliseconds = milliseconds;
            return;
        }

        JitterMilliseconds += (Math.Abs(milliseconds - PingMilliseconds) - JitterMilliseconds) * Smoothing;
        PingMilliseconds += (milliseconds - PingMilliseconds) * Smoothing;
    }
}
