using System.Numerics;

namespace Game.Simulation;

/// <summary>
/// Hands out one of <c>count</c> things nobody holds (a death voice, a player color), given who holds what as a
/// bit mask: random among the free ones, any one when all are taken.
/// </summary>
public static class FreeIndex
{
    /// <summary>Most things there can be: the bits of a taken mask.</summary>
    public const int MaxCount = 32;

    /// <summary>
    /// A random index below <paramref name="count"/> whose bit is clear in <paramref name="takenMask"/>.
    /// </summary>
    public static int Pick(uint takenMask, int count, SeededRandom random)
    {
        var allMask = count == MaxCount ? uint.MaxValue : (1u << count) - 1;
        var free = ~takenMask & allMask;
        if (free == 0)
        {
            return random.NextInt(0, count);
        }

        var skip = random.NextInt(0, BitOperations.PopCount(free));
        for (var i = 0; i < skip; i++)
        {
            free &= free - 1;
        }

        return BitOperations.TrailingZeroCount(free);
    }
}
