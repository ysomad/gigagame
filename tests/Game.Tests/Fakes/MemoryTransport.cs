using Game.Net.LinkSim;
using Game.Net.Transport;

using System;

namespace Game.Tests.Fakes;

/// <summary>In-memory transport: instant, lossless, ordered. Wrap it in LaggedTransport for bad networks.</summary>
public sealed class MemoryTransport : ITransport
{
    private const int MaxPeers = 16;
    private const int QueueCapacity = 4096;

    private readonly DelayedPacketQueue _incoming = new(QueueCapacity);
    private readonly MemoryTransport?[] _peers = new MemoryTransport?[MaxPeers];
    private readonly int[] _idsOnRemote = new int[MaxPeers];
    private int _nextPeerId = 1;

    /// <summary>Connects two endpoints; both get a Connected event.</summary>
    public static void Link(MemoryTransport a, MemoryTransport b)
    {
        var idOnA = a.AddPeer(b);
        var idOnB = b.AddPeer(a);
        a._idsOnRemote[idOnA] = idOnB;
        b._idsOnRemote[idOnB] = idOnA;
        a.Deliver(TransportEventKind.Connected, idOnA, Channel.Reliable, ReadOnlySpan<byte>.Empty);
        b.Deliver(TransportEventKind.Connected, idOnB, Channel.Reliable, ReadOnlySpan<byte>.Empty);
    }

    public void Poll()
    {
    }

    public void Flush()
    {
    }

    public void Send(int peerId, Channel channel, ReadOnlySpan<byte> data)
    {
        _peers[peerId]?.Deliver(TransportEventKind.Data, _idsOnRemote[peerId], channel, data);
    }

    public bool TryReceive(Span<byte> buffer, out ReceivedPacket packet) =>
        _incoming.TryDequeueDue(0, buffer, out packet);

    public void Disconnect(int peerId)
    {
        var remote = _peers[peerId];
        if (remote == null)
        {
            return;
        }

        var idOnRemote = _idsOnRemote[peerId];
        remote._peers[idOnRemote] = null;
        remote.Deliver(TransportEventKind.Disconnected, idOnRemote, Channel.Reliable, ReadOnlySpan<byte>.Empty);
        _peers[peerId] = null;
        Deliver(TransportEventKind.Disconnected, peerId, Channel.Reliable, ReadOnlySpan<byte>.Empty);
    }

    private int AddPeer(MemoryTransport remote)
    {
        var id = _nextPeerId++;
        _peers[id] = remote;
        return id;
    }

    private void Deliver(TransportEventKind kind, int fromPeerId, Channel channel, ReadOnlySpan<byte> data)
    {
        _incoming.TryEnqueue(new ReceivedPacket(kind, fromPeerId, channel, data.Length), data, 0);
    }
}
