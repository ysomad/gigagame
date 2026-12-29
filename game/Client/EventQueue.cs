namespace Game.Client;

/// <summary>
/// Fixed first-in first-out queue; when full, the oldest item is dropped. Allocates nothing after
/// construction.
/// </summary>
public sealed class EventQueue<T>
    where T : struct
{
    private readonly T[] _items;
    private int _first;

    public EventQueue(int capacity)
    {
        _items = new T[capacity];
    }

    public int Count { get; private set; }

    public void Enqueue(in T item)
    {
        if (Count == _items.Length)
        {
            _first = (_first + 1) % _items.Length;
            Count--;
        }

        _items[(_first + Count) % _items.Length] = item;
        Count++;
    }

    public bool TryDequeue(out T item)
    {
        if (Count == 0)
        {
            item = default;
            return false;
        }

        item = _items[_first];
        _first = (_first + 1) % _items.Length;
        Count--;
        return true;
    }

    public void Clear()
    {
        _first = 0;
        Count = 0;
    }
}
