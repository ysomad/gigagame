using System;

namespace Game.Simulation;

/// <summary>FNV-1a, 32-bit: the hash client and server compare on connect.</summary>
public static class Fnv
{
    public const uint Offset = 2166136261;

    private const uint Prime = 16777619;

    /// <summary>Mixes the four bytes of <paramref name="value"/>, lowest first.</summary>
    public static uint Mix(uint hash, uint value)
    {
        for (var shift = 0; shift < 32; shift += 8)
        {
            hash = (hash ^ ((value >> shift) & 0xFF)) * Prime;
        }

        return hash;
    }

    public static uint Mix(uint hash, float value) => Mix(hash, BitConverter.SingleToUInt32Bits(value));
}
