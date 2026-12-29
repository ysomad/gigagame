using Game.Net.LinkSim;
using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Simulation;
using Game.Tests.Fakes;

using System;

using NUnit.Framework;

namespace Game.Tests.Net.LinkSim;

public class LaggedTransportTests
{
    private readonly byte[] _buffer = new byte[PacketLimits.MaxPacketBytes];
    private ManualTimeSource _time = null!;
    private MemoryTransport _remote = null!;
    private int _remotePeer;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeSource();
        _remote = new MemoryTransport();
    }

    [Test]
    public void DelaysBothDirections()
    {
        var lagged = Create(LinkConditions.FromPing(100, 0, 0));
        lagged.Send(1, Channel.Unreliable, new byte[] { 7 });
        lagged.Poll();
        Assert.That(_remote.TryReceive(_buffer, out _), Is.False);

        _time.NowSeconds += 0.05;
        lagged.Poll();
        Assert.That(_remote.TryReceive(_buffer, out var packet), Is.True);
        Assert.That(packet.Length, Is.EqualTo(1));

        _remote.Send(_remotePeer, Channel.Unreliable, new byte[] { 8 });
        lagged.Poll();
        Assert.That(lagged.TryReceive(_buffer, out _), Is.False);
        _time.NowSeconds += 0.05;
        Assert.That(lagged.TryReceive(_buffer, out _), Is.True);
    }

    [Test]
    public void DropsAboutTheLossRateOfUnreliablePackets()
    {
        var lagged = Create(LinkConditions.FromPing(0, 0, 2));
        const int sent = 20000;
        var received = 0;
        for (var i = 0; i < sent; i++)
        {
            lagged.Send(1, Channel.Unreliable, new byte[] { 1 });
            lagged.Poll();
            received += Drain(_remote);
        }

        Assert.That(1.0 - received / (double)sent, Is.InRange(0.015, 0.025));
    }

    [Test]
    public void ReliablePacketsArriveAllAndInOrder()
    {
        var lagged = Create(new LinkConditions(0.05, 0.04, 1f));
        for (var i = 0; i < 100; i++)
        {
            lagged.Send(1, Channel.Reliable, new[] { (byte)i });
            _time.NowSeconds += 0.001;
        }

        _time.NowSeconds += 1;
        lagged.Poll();
        for (var i = 0; i < 100; i++)
        {
            Assert.That(_remote.TryReceive(_buffer, out _), Is.True);
            Assert.That(_buffer[0], Is.EqualTo(i));
        }
    }

    private LaggedTransport Create(LinkConditions conditions)
    {
        var local = new MemoryTransport();
        MemoryTransport.Link(local, _remote);
        var lagged = new LaggedTransport(local, _time, new SeededRandom(1), conditions);
        lagged.Poll();
        _time.NowSeconds = 10;
        while (lagged.TryReceive(_buffer, out _))
        {
        }

        _remote.TryReceive(_buffer, out var connected);
        _remotePeer = connected.PeerId;
        return lagged;
    }

    private int Drain(ITransport transport)
    {
        var count = 0;
        while (transport.TryReceive(_buffer.AsSpan(), out _))
        {
            count++;
        }

        return count;
    }
}
