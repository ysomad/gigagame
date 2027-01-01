using System;

using Game.Simulation;
using Game.Simulation.Packing;

using Godot;

namespace Game.Net.Protocol;

/// <summary>Reads what <see cref="BitWriter"/> wrote. Never throws: bad data sets <see cref="HasError"/>.</summary>
public ref struct BitReader
{
    private readonly ReadOnlySpan<byte> _buffer;
    private int _bitPosition;

    public BitReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        _bitPosition = 0;
        HasError = false;
    }

    /// <summary>Read past the end or a value out of range; everything read is untrusted.</summary>
    public bool HasError { get; private set; }

    public uint ReadBits(int bitCount)
    {
        if (_bitPosition + bitCount > _buffer.Length * 8)
        {
            HasError = true;
            return 0;
        }

        var result = 0u;
        var shift = 0;
        while (bitCount > 0)
        {
            var bitOffset = _bitPosition & 7;
            var chunk = Math.Min(8 - bitOffset, bitCount);
            var bits = (uint)(_buffer[_bitPosition >> 3] >> bitOffset) & ((1u << chunk) - 1);
            result |= bits << shift;
            shift += chunk;
            bitCount -= chunk;
            _bitPosition += chunk;
        }

        return result;
    }

    public bool ReadBool() => ReadBits(1) != 0;

    public int ReadRanged(int min, int max)
    {
        var offset = ReadBits(BitWriter.BitsForRange(min, max));
        if (offset > (uint)(max - min))
        {
            HasError = true;
            return min;
        }

        return (int)(min + offset);
    }

    public long ReadTick() => ReadBits(32);

    public Vector3 ReadVector(float limit, int bitCount)
    {
        var x = ReadQuantized(limit, bitCount);
        var y = ReadQuantized(limit, bitCount);
        var z = ReadQuantized(limit, bitCount);
        return new Vector3(x, y, z);
    }

    private float ReadQuantized(float limit, int bitCount)
    {
        var maxStep = Quantization.MaxStep(bitCount);
        return Quantization.FromSteps(ReadRanged(-maxStep, maxStep), limit, bitCount);
    }
}
