using System;

using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Simulation;

namespace Game.Net.LinkSim;

/// <summary>
/// Wraps a transport with latency, jitter and loss in both directions: the bad-network simulator for
/// tests and for live checks. Reliable packets keep their order and are never dropped.
/// </summary>
public sealed class LaggedTransport : ITransport
{
    private const int QueueCapacity = 2048;

    private readonly ITransport _inner;
    private readonly ITimeSource _time;
    private readonly SeededRandom _random;
    private readonly LinkConditions _conditions;
    private readonly DelayedPacketQueue _outbound = new(QueueCapacity);
    private readonly DelayedPacketQueue _inbound = new(QueueCapacity);
    private readonly byte[] _scratch = new byte[PacketLimits.MaxPacketBytes];
    private double _lastOutboundReliableAt;
    private double _lastInboundReliableAt;

    public LaggedTransport(ITransport inner, ITimeSource time, SeededRandom random, LinkConditions conditions)
    {
        _inner = inner;
        _time = time;
        _random = random;
        _conditions = conditions;
    }

    public void Poll()
    {
        SendDue();
        _inner.Poll();
        while (_inner.TryReceive(_scratch, out var received))
        {
            var deliverAt = DeliveryTime(received.Kind, received.Channel, ref _lastInboundReliableAt);
            if (deliverAt >= 0)
            {
                _inbound.TryEnqueue(received, _scratch.AsSpan(0, received.Length), deliverAt);
            }
        }
    }

    public void Send(int peerId, Channel channel, ReadOnlySpan<byte> data)
    {
        var deliverAt = DeliveryTime(TransportEventKind.Data, channel, ref _lastOutboundReliableAt);
        if (deliverAt >= 0)
        {
            var packet = new ReceivedPacket(TransportEventKind.Data, peerId, channel, data.Length);
            _outbound.TryEnqueue(packet, data, deliverAt);
        }
    }

    public void Flush()
    {
        SendDue();
        _inner.Flush();
    }

    public bool TryReceive(Span<byte> buffer, out ReceivedPacket packet)
    {
        return _inbound.TryDequeueDue(_time.NowSeconds, buffer, out packet);
    }

    public void Disconnect(int peerId) => _inner.Disconnect(peerId);

    private void SendDue()
    {
        var now = _time.NowSeconds;
        while (_outbound.TryDequeueDue(now, _scratch, out var packet))
        {
            _inner.Send(packet.PeerId, packet.Channel, _scratch.AsSpan(0, packet.Length));
        }
    }

    /// <summary>When the packet arrives, or -1 when it is lost.</summary>
    private double DeliveryTime(TransportEventKind kind, Channel channel, ref double lastReliableAt)
    {
        var isUnreliableData = kind == TransportEventKind.Data && channel == Channel.Unreliable;
        if (isUnreliableData && _random.NextFloat() < _conditions.LossRate)
        {
            return -1;
        }

        var jitter = (_random.NextFloat() * 2 - 1) * _conditions.JitterSeconds;
        var deliverAt = _time.NowSeconds + Math.Max(0, _conditions.OneWayLatencySeconds + jitter);
        if (isUnreliableData)
        {
            return deliverAt;
        }

        lastReliableAt = Math.Max(lastReliableAt, deliverAt);
        return lastReliableAt;
    }
}
