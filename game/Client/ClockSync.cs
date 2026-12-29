using Game.Simulation;

namespace Game.Client;

/// <summary>
/// Keeps the client tick ahead of the server so inputs arrive a few ticks before they are needed.
/// Reads the input slack the server reports and nudges the client's time scale; jumps the tick only
/// when it is far off.
/// </summary>
public sealed class ClockSync
{
    public const int TargetSlackTicks = 4;
    public const int SlackToleranceTicks = 2;

    /// <summary>A larger error moves the tick at once instead of drifting toward it.</summary>
    public const int JumpThresholdTicks = 16;

    public const double FasterScale = 1.05;
    public const double SlowerScale = 0.95;

    /// <summary>
    /// After a jump, slack reports already in flight still describe the old tick; ignore them for
    /// longer than a round trip.
    /// </summary>
    public const int JumpSettleTicks = SimulationRate.TicksPerSecond / 2;

    private bool _isSynced;
    private int _settleTicksLeft;

    public double TimeScale { get; private set; } = 1.0;

    /// <summary>Counts down the settle time; call once per client tick.</summary>
    public void OnTick()
    {
        if (_settleTicksLeft > 0)
        {
            _settleTicksLeft--;
        }
    }

    /// <summary>Takes a reported slack; returns how many ticks to move the client tick now (often 0).</summary>
    public int OnSlack(int slackTicks)
    {
        if (_settleTicksLeft > 0)
        {
            TimeScale = 1.0;
            return 0;
        }

        var error = slackTicks - TargetSlackTicks;
        var needsJump = error > JumpThresholdTicks || error < -JumpThresholdTicks;
        if (needsJump || (!_isSynced && (error > SlackToleranceTicks || error < -SlackToleranceTicks)))
        {
            _isSynced = true;
            _settleTicksLeft = JumpSettleTicks;
            TimeScale = 1.0;
            return -error;
        }

        _isSynced = true;
        TimeScale = error < -SlackToleranceTicks ? FasterScale : error > SlackToleranceTicks ? SlowerScale : 1.0;
        return 0;
    }
}
