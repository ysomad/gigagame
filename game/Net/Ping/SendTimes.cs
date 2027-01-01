using System;

namespace Game.Net.Ping;

/// <summary>
/// When each of the recent ticks' messages was sent, in real seconds; allocation-free after construction.
/// </summary>
public sealed class SendTimes
{
    private readonly long[] _ticks;
    private readonly double[] _seconds;
    private readonly int _mask;

    /// <param name="capacity">A power of two: how many recent ticks are kept.</param>
    public SendTimes(int capacity)
    {
        if (capacity <= 0 || (capacity & (capacity - 1)) != 0)
        {
            throw new ArgumentException("Capacity must be a power of two.", nameof(capacity));
        }

        _ticks = new long[capacity];
        _seconds = new double[capacity];
        _mask = capacity - 1;
        Clear();
    }

    public void Record(long tick, double seconds)
    {
        var index = (int)(tick & _mask);
        _ticks[index] = tick;
        _seconds[index] = seconds;
    }

    public bool TryGet(long tick, out double seconds)
    {
        var index = (int)(tick & _mask);
        seconds = _seconds[index];
        return _ticks[index] == tick;
    }

    public void Clear()
    {
        for (var i = 0; i < _ticks.Length; i++)
        {
            _ticks[i] = long.MinValue;
        }
    }
}
