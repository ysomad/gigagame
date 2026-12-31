using System;

namespace Game.Combat.Projectiles;

/// <summary>
/// Projectiles in flight in a fixed array, each with an id unique among them. Allocates nothing after construction.
/// </summary>
public sealed class ProjectilePool
{
    /// <summary>Far more than ten players can keep in the air: a rocket a second each lives a few seconds.</summary>
    public const int Capacity = 64;

    private readonly Projectile[] _items = new Projectile[Capacity];
    private readonly bool[] _active = new bool[Capacity];
    private byte _nextId;

    public int Count { get; private set; }

    public bool IsActive(int index) => _active[index];

    public ref Projectile this[int index] => ref _items[index];

    /// <summary>The next id <see cref="TryAdd"/> gives.</summary>
    public byte NextId => _nextId;

    /// <summary>Puts <paramref name="projectile"/> in flight under the next id; false when the pool is full.</summary>
    public bool TryAdd(in Projectile projectile, out int index)
    {
        index = Array.IndexOf(_active, false);
        if (index < 0)
        {
            return false;
        }

        _items[index] = projectile;
        _items[index].Id = _nextId++;
        _active[index] = true;
        Count++;
        return true;
    }

    public void Remove(int index)
    {
        if (_active[index])
        {
            _active[index] = false;
            Count--;
        }
    }

    public void Clear()
    {
        Array.Clear(_active);
        Count = 0;
    }
}
