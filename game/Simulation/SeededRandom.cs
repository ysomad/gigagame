using System;

namespace Game.Simulation;

/// <summary>
/// xorshift64* generator: deterministic for a seed, allocation-free. Seeded per match so server and client agree.
/// </summary>
public sealed class SeededRandom
{
    private const ulong ZeroSeedReplacement = 0x9E3779B97F4A7C15UL;
    private const ulong Multiplier = 2685821657736338717UL;
    private const int FloatMantissaBits = 24;

    private ulong _state;

    public SeededRandom(ulong seed)
    {
        _state = seed == 0 ? ZeroSeedReplacement : seed;
    }

    /// <summary>An integer in [minInclusive, maxExclusive).</summary>
    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        }

        var range = (ulong)((long)maxExclusive - minInclusive);
        return (int)(minInclusive + (long)(NextUInt64() % range));
    }

    /// <summary>A float in [0, 1).</summary>
    public float NextFloat()
    {
        return (NextUInt64() >> (64 - FloatMantissaBits)) * (1f / (1 << FloatMantissaBits));
    }

    private ulong NextUInt64()
    {
        _state ^= _state >> 12;
        _state ^= _state << 25;
        _state ^= _state >> 27;
        return _state * Multiplier;
    }
}
