using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Tests.Fakes;

using System;

using NUnit.Framework;

namespace Game.Tests.Net.Transport;

public class CountingTransportTests
{
    [Test]
    public void CountsDataBothWaysButNotConnectionEvents()
    {
        var server = new MemoryTransport();
        var client = new MemoryTransport();
        MemoryTransport.Link(server, client);
        var counting = new CountingTransport(client);
        var buffer = new byte[PacketLimits.MaxPacketBytes];

        Assert.That(counting.TryReceive(buffer, out var connected), Is.True);
        Assert.That(connected.Kind, Is.EqualTo(TransportEventKind.Connected));

        counting.Send(connected.PeerId, Channel.Unreliable, new byte[10]);
        counting.Send(connected.PeerId, Channel.Reliable, new byte[5]);
        server.TryReceive(buffer, out var serverConnected);
        server.Send(serverConnected.PeerId, Channel.Unreliable, new byte[7]);
        while (counting.TryReceive(buffer, out _))
        {
        }

        Assert.That(counting.PacketsSent, Is.EqualTo(2));
        Assert.That(counting.BytesSent, Is.EqualTo(15));
        Assert.That(counting.PacketsReceived, Is.EqualTo(1));
        Assert.That(counting.BytesReceived, Is.EqualTo(7));
    }

    [Test]
    public void SendsAndReceivesAllocateNothing()
    {
        var server = new MemoryTransport();
        var client = new MemoryTransport();
        MemoryTransport.Link(server, client);
        var counting = new CountingTransport(client);
        Span<byte> buffer = stackalloc byte[64];
        Span<byte> data = stackalloc byte[16];
        counting.TryReceive(buffer, out var connected);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            counting.Send(connected.PeerId, Channel.Unreliable, data);
            counting.TryReceive(buffer, out _);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
