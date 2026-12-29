namespace Game.Simulation;

/// <summary>Turns frame time into a whole number of simulation ticks.</summary>
public sealed class FixedTickLoop
{
    /// <summary>Ticks one frame may run; a longer stall drops the backlog instead of catching up.</summary>
    public const int MaxCatchUpTicks = SimulationRate.TicksPerSecond / 4;

    private double _accumulatedSeconds;

    /// <summary>Speed of simulated time; the client nudges it to stay ahead of the server.</summary>
    public double TimeScale { get; set; } = 1.0;

    /// <summary>How far into the next tick the frame is, 0 to 1, for drawing between ticks.</summary>
    public float TickFraction => (float)(_accumulatedSeconds / SimulationRate.TickDt);

    /// <summary>Adds frame time and returns how many ticks to run now.</summary>
    public int Advance(double elapsedSeconds)
    {
        _accumulatedSeconds += elapsedSeconds * TimeScale;
        var ticks = (int)(_accumulatedSeconds / SimulationRate.TickDt);
        if (ticks > MaxCatchUpTicks)
        {
            _accumulatedSeconds = 0;
            return MaxCatchUpTicks;
        }

        _accumulatedSeconds -= ticks * (double)SimulationRate.TickDt;
        return ticks;
    }
}
