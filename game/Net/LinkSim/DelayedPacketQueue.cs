using Game.Net.Protocol;
using Game.Net.Transport;

using System;

namespace Game.Net.LinkSim;

/// <summary>Packets held until their delivery time. Fixed capacity; drops when full; allocates nothing.</summary>
public sealed class DelayedPacketQueue
{
    private readonly byte[][] _data;
    private readonly ReceivedPacket[] _packets;
    private readonly double[] _deliverAt;
    private readonly long[] _sequence;
    private long _nextSequence;
    private int _count;

    public DelayedPacketQueue(int capacity)
    {
        _data = new byte[capacity][];
        _packets = new ReceivedPacket[capacity];
        _deliverAt = new double[capacity];
        _sequence = new long[capacity];
        for (var i = 0; i < capacity; i++)
        {
            _data[i] = new byte[PacketLimits.MaxPacketBytes];
        }
    }

    public bool TryEnqueue(in ReceivedPacket packet, ReadOnlySpan<byte> data, double deliverAt)
    {
        if (_count == _packets.Length || data.Length > PacketLimits.MaxPacketBytes)
        {
            return false;
        }

        data.CopyTo(_data[_count]);
        _packets[_count] = packet;
        _deliverAt[_count] = deliverAt;
        _sequence[_count] = _nextSequence++;
        _count++;
        return true;
    }

    /// <summary>Takes the earliest packet due by <paramref name="now"/>; ties go in enqueue order.</summary>
    public bool TryDequeueDue(double now, Span<byte> buffer, out ReceivedPacket packet)
    {
        var earliest = -1;
        for (var i = 0; i < _count; i++)
        {
            if (_deliverAt[i] <= now && (earliest < 0 || IsBefore(i, earliest)))
            {
                earliest = i;
            }
        }

        if (earliest < 0 || _packets[earliest].Length > buffer.Length)
        {
            packet = default;
            return false;
        }

        packet = _packets[earliest];
        _data[earliest].AsSpan(0, packet.Length).CopyTo(buffer);
        RemoveAt(earliest);
        return true;
    }

    private bool IsBefore(int index, int other)
    {
        return _deliverAt[index] < _deliverAt[other]
            || (_deliverAt[index] == _deliverAt[other] && _sequence[index] < _sequence[other]);
    }

    private void RemoveAt(int index)
    {
        _count--;
        if (index == _count)
        {
            return;
        }

        (_data[index], _data[_count]) = (_data[_count], _data[index]);
        _packets[index] = _packets[_count];
        _deliverAt[index] = _deliverAt[_count];
        _sequence[index] = _sequence[_count];
    }
}
