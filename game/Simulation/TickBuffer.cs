namespace Game.Simulation;

/// <summary>
/// Fixed ring of values keyed by tick. Old ticks are overwritten; allocates nothing after construction.
/// </summary>
public sealed class TickBuffer<T>
    where T : struct
{
    private const long NoTick = long.MinValue;

    private readonly T[] _values;
    private readonly long[] _ticks;

    public TickBuffer(int capacity)
    {
        _values = new T[capacity];
        _ticks = new long[capacity];
        Clear();
    }

    public int Capacity => _values.Length;

    public void Set(long tick, in T value)
    {
        var index = IndexOf(tick);
        _values[index] = value;
        _ticks[index] = tick;
    }

    public bool TryGet(long tick, out T value)
    {
        var index = IndexOf(tick);
        if (_ticks[index] != tick)
        {
            value = default;
            return false;
        }

        value = _values[index];
        return true;
    }

    public void Clear()
    {
        for (var i = 0; i < _ticks.Length; i++)
        {
            _ticks[i] = NoTick;
        }
    }

    private int IndexOf(long tick)
    {
        var index = tick % _values.Length;
        return (int)(index < 0 ? index + _values.Length : index);
    }
}
