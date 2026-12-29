namespace Game.Debug;

/// <summary>Turns a growing total into a per-second rate, updated once a second.</summary>
public sealed class RateMeter
{
    private long _totalAtStart;
    private double _seconds;

    public double PerSecond { get; private set; }

    public void Update(long total, double deltaSeconds)
    {
        _seconds += deltaSeconds;
        if (_seconds < 1.0)
        {
            return;
        }

        PerSecond = (total - _totalAtStart) / _seconds;
        _totalAtStart = total;
        _seconds = 0;
    }
}
