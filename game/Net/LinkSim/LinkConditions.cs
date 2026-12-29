namespace Game.Net.LinkSim;

/// <summary>Bad-network settings added in each direction by <see cref="LaggedTransport"/>.</summary>
public readonly struct LinkConditions
{
    private const double SecondsPerMillisecond = 0.001;
    private const float RatePerPercent = 0.01f;

    public LinkConditions(double oneWayLatencySeconds, double jitterSeconds, float lossRate)
    {
        OneWayLatencySeconds = oneWayLatencySeconds;
        JitterSeconds = jitterSeconds;
        LossRate = lossRate;
    }

    public double OneWayLatencySeconds { get; }

    /// <summary>Each packet's delay varies by up to this much either way, so packets can reorder.</summary>
    public double JitterSeconds { get; }

    /// <summary>Share of unreliable packets dropped, 0 to 1. Reliable packets are never dropped.</summary>
    public float LossRate { get; }

    /// <summary>Settings for a target ping: half the round trip is added in each direction.</summary>
    public static LinkConditions FromPing(int pingMilliseconds, int jitterMilliseconds, float lossPercent)
    {
        return new LinkConditions(
            pingMilliseconds * SecondsPerMillisecond / 2,
            jitterMilliseconds * SecondsPerMillisecond,
            lossPercent * RatePerPercent);
    }
}
