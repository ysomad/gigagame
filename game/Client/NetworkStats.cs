using Game.Net.Messages;
using Game.Net.Players;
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

    /// <summary>Input send times kept: longer than any round trip worth measuring.</summary>
    private const int InputTimesCapacity = 512;

    private readonly SendTimes _inputTimes = new(InputTimesCapacity);
    private long _newestSnapshotTick = long.MinValue;
    private SmoothedPing _ping;
    private int _settleTicksLeft;
    private int _windowTicks;
    private int _receivedInWindow;
    private int _missedInWindow;
    private int _correctionsInWindow;

    /// <summary>
    /// Network round trip, as Source engines show it: from sending an input until a snapshot shows the server
    /// has it, less the time the server held it. Frame and tick waits on either end are not in it.
    /// </summary>
    public double PingMilliseconds => _ping.Value;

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

    /// <summary>The input of <paramref name="tick"/> went out at <paramref name="seconds"/>, real time.</summary>
    public void OnInputSent(long tick, double seconds)
    {
        _inputTimes.Record(tick, seconds);
    }

    /// <summary>
    /// A snapshot newer than any before, arrived at <paramref name="arrivedSeconds"/>. The server has inputs
    /// up to <c>serverTick + inputSlack</c>, the newest of them held for <paramref name="inputHeldSeconds"/>.
    /// </summary>
    public void OnSnapshot(long serverTick, int inputSlack, double inputHeldSeconds, double arrivedSeconds)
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

        if (!_inputTimes.TryGet(serverTick + inputSlack, out var sentSeconds))
        {
            return;
        }

        var milliseconds = SmoothedPing.RoundTripMilliseconds(sentSeconds, arrivedSeconds, inputHeldSeconds);
        if (!double.IsNaN(milliseconds))
        {
            AddPingSample(milliseconds);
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
        _inputTimes.Clear();
        _settleTicksLeft = ClockSync.JumpSettleTicks;
    }

    private void AddPingSample(double milliseconds)
    {
        if (_ping.HasValue)
        {
            JitterMilliseconds +=
                (Math.Abs(milliseconds - _ping.Value) - JitterMilliseconds) * SmoothedPing.Smoothing;
        }

        _ping.Add(milliseconds);
    }
}
