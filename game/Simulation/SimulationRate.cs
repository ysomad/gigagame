using System;

namespace Game.Simulation;

/// <summary>The only place that defines the simulation and snapshot rates.</summary>
public static class SimulationRate
{
    public const int TicksPerSecond = 128;

    public const int TicksPerSnapshot = 2;

    public const int SnapshotsPerSecond = TicksPerSecond / TicksPerSnapshot;

    /// <summary>Seconds per tick. 1/128 is exact in binary floating point.</summary>
    public const float TickDt = 1f / TicksPerSecond;

    public const double MillisecondsPerTick = 1000.0 / TicksPerSecond;

    public static bool IsSnapshotTick(long tick) => tick % TicksPerSnapshot == 0;

    /// <summary>The nearest whole number of ticks.</summary>
    public static int ToTicks(double seconds) =>
        (int)Math.Round(seconds * TicksPerSecond, MidpointRounding.AwayFromZero);

    public static float ToSeconds(int ticks) => ticks * TickDt;
}
