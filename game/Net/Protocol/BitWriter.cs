using Game.Simulation;
using Game.Simulation.Packing;

using System;

using Godot;

namespace Game.Net.Protocol;

/// <summary>Writes bit-packed values into a caller's buffer, low bits first. Never throws on overflow.</summary>
public ref struct BitWriter
{
    private readonly Span<byte> _buffer;
    private int _bitPosition;

    public BitWriter(Span<byte> buffer)
    {
        _buffer = buffer;
        _bitPosition = 0;
        HasOverflowed = false;
    }

    /// <summary>A write did not fit; the written bytes are incomplete.</summary>
    public bool HasOverflowed { get; private set; }

    public readonly int BytesWritten => (_bitPosition + 7) >> 3;

    /// <summary>Writes the low <paramref name="bitCount"/> bits (0 to 32) of <paramref name="value"/>.</summary>
    public void WriteBits(uint value, int bitCount)
    {
        if (_bitPosition + bitCount > _buffer.Length * 8)
        {
            HasOverflowed = true;
            return;
        }

        while (bitCount > 0)
        {
            var byteIndex = _bitPosition >> 3;
            var bitOffset = _bitPosition & 7;
            var chunk = Math.Min(8 - bitOffset, bitCount);
            if (bitOffset == 0)
            {
                _buffer[byteIndex] = 0;
            }

            _buffer[byteIndex] |= (byte)((value & ((1u << chunk) - 1)) << bitOffset);
            value >>= chunk;
            bitCount -= chunk;
            _bitPosition += chunk;
        }
    }

    public void WriteBool(bool value) => WriteBits(value ? 1u : 0u, 1);

    /// <summary>Writes an int in [min, max] with just enough bits; values outside are clamped.</summary>
    public void WriteRanged(int value, int min, int max)
    {
        var clamped = Math.Clamp(value, min, max);
        WriteBits((uint)(clamped - min), BitsForRange(min, max));
    }

    /// <summary>Writes a tick in 32 bits; enough for a year of play at 128 Hz.</summary>
    public void WriteTick(long tick) => WriteBits((uint)tick, 32);

    /// <summary>Each component as a <see cref="Quantization"/> step in [-limit, limit].</summary>
    public void WriteVector(Vector3 value, float limit, int bitCount)
    {
        WriteQuantized(value.X, limit, bitCount);
        WriteQuantized(value.Y, limit, bitCount);
        WriteQuantized(value.Z, limit, bitCount);
    }

    public static int BitsForRange(int min, int max) =>
        32 - System.Numerics.BitOperations.LeadingZeroCount((uint)(max - min));

    private void WriteQuantized(float value, float limit, int bitCount)
    {
        var maxStep = Quantization.MaxStep(bitCount);
        WriteRanged(Quantization.ToSteps(value, limit, bitCount), -maxStep, maxStep);
    }
}
