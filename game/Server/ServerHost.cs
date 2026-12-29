using System.Diagnostics;

using Godot;

namespace Game.Server;

/// <summary>Drives the server session from frames and logs CPU time per tick once a second.</summary>
public partial class ServerHost : Node
{
    private readonly ServerSession _session;
    private long _ticksAtReport;
    private long _busyTimestamp;
    private long _worstFrameTimestamp;
    private double _secondsSinceReport;

    public ServerHost(ServerSession session)
    {
        _session = session;
    }

    public int PlayerCount => _session.PlayerCount;

    /// <summary>Ticks run in the last full second.</summary>
    public long TicksPerSecond { get; private set; }

    /// <summary>Average CPU time per tick in the last full second.</summary>
    public double AverageTickMicroseconds { get; private set; }

    /// <summary>Longest frame of ticks in the last full second.</summary>
    public double WorstFrameMicroseconds { get; private set; }

    public override void _Process(double delta)
    {
        var started = Stopwatch.GetTimestamp();
        _session.Update(delta);
        var elapsed = Stopwatch.GetTimestamp() - started;
        _busyTimestamp += elapsed;
        if (elapsed > _worstFrameTimestamp)
        {
            _worstFrameTimestamp = elapsed;
        }

        _secondsSinceReport += delta;
        if (_secondsSinceReport >= 1.0)
        {
            Report();
        }
    }

    private void Report()
    {
        TicksPerSecond = _session.CurrentTick - _ticksAtReport;
        AverageTickMicroseconds = TicksPerSecond > 0 ? ToMicroseconds(_busyTimestamp) / TicksPerSecond : 0;
        WorstFrameMicroseconds = ToMicroseconds(_worstFrameTimestamp);
        GD.Print(
            "server tick ", _session.CurrentTick, ", ", TicksPerSecond, " ticks/s, players ", PlayerCount,
            ", avg ", AverageTickMicroseconds.ToString("F1"), " us/tick, worst frame ",
            WorstFrameMicroseconds.ToString("F1"), " us");
        _ticksAtReport = _session.CurrentTick;
        _busyTimestamp = 0;
        _worstFrameTimestamp = 0;
        _secondsSinceReport = 0;
    }

    private static double ToMicroseconds(long timestamp) => timestamp * 1_000_000.0 / Stopwatch.Frequency;
}
