using System;

namespace Game.Net.Transport;

/// <summary>
/// Passes everything to another transport and counts packets and payload bytes each way (without
/// ENet and UDP headers). For debugging; allocation-free.
/// </summary>
public sealed class CountingTransport : ITransport
{
    private readonly ITransport _inner;

    public CountingTransport(ITransport inner)
    {
        _inner = inner;
    }

    public long PacketsSent { get; private set; }

    public long BytesSent { get; private set; }

    public long PacketsReceived { get; private set; }

    public long BytesReceived { get; private set; }

    public void Poll() => _inner.Poll();

    public void Send(int peerId, Channel channel, ReadOnlySpan<byte> data)
    {
        PacketsSent++;
        BytesSent += data.Length;
        _inner.Send(peerId, channel, data);
    }

    public void Flush() => _inner.Flush();

    public bool TryReceive(Span<byte> buffer, out ReceivedPacket packet)
    {
        if (!_inner.TryReceive(buffer, out packet))
        {
            return false;
        }

        if (packet.Kind == TransportEventKind.Data)
        {
            PacketsReceived++;
            BytesReceived += packet.Length;
        }

        return true;
    }

    public void Disconnect(int peerId) => _inner.Disconnect(peerId);
}
