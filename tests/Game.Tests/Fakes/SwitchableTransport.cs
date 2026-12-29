using Game.Net.Transport;

using System;

namespace Game.Tests.Fakes;

/// <summary>Drops every outgoing packet while <see cref="DropOutgoing"/> is set.</summary>
public sealed class SwitchableTransport : ITransport
{
    private readonly ITransport _inner;

    public SwitchableTransport(ITransport inner)
    {
        _inner = inner;
    }

    public bool DropOutgoing { get; set; }

    public void Poll() => _inner.Poll();

    public void Send(int peerId, Channel channel, ReadOnlySpan<byte> data)
    {
        if (!DropOutgoing)
        {
            _inner.Send(peerId, channel, data);
        }
    }

    public void Flush() => _inner.Flush();

    public bool TryReceive(Span<byte> buffer, out ReceivedPacket packet) => _inner.TryReceive(buffer, out packet);

    public void Disconnect(int peerId) => _inner.Disconnect(peerId);
}
