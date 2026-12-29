using System.Globalization;

namespace Game.Net.LinkSim;

/// <summary>A bad network added on purpose to test netcode: round-trip ping, jitter and loss of packets.</summary>
public readonly record struct SimulatedNetwork(int PingMilliseconds, int JitterMilliseconds, float LossPercent)
{
    private const float MaxLossPercent = 100f;

    public bool IsActive => PingMilliseconds > 0 || JitterMilliseconds > 0 || LossPercent > 0;

    public LinkConditions Link => LinkConditions.FromPing(PingMilliseconds, JitterMilliseconds, LossPercent);

    /// <summary>Why these values make no network, or null when they are fine.</summary>
    public string? WhyInvalid()
    {
        if (PingMilliseconds < 0)
        {
            return "simulated ping is negative: " + PingMilliseconds.ToString(CultureInfo.InvariantCulture);
        }

        if (JitterMilliseconds < 0)
        {
            return "simulated jitter is negative: " + JitterMilliseconds.ToString(CultureInfo.InvariantCulture);
        }

        if (LossPercent is < 0 or > MaxLossPercent || float.IsNaN(LossPercent))
        {
            return "simulated loss is not 0 to 100 percent: " + LossPercent.ToString(CultureInfo.InvariantCulture);
        }

        return null;
    }
}
