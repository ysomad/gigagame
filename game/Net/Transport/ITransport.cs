using System;

namespace Game.Net.Transport;

/// <summary>Packet transport. Nothing outside the adapter sees the underlying library.</summary>
public interface ITransport
{
    /// <summary>Pumps the underlying connection; call once per frame before receiving.</summary>
    void Poll();

    void Send(int peerId, Channel channel, ReadOnlySpan<byte> data);

    /// <summary>Puts what was sent on the wire now; call once per frame after sending.</summary>
    void Flush();

    /// <summary>
    /// Copies the next packet into <paramref name="buffer"/>, or reports a connect or disconnect;
    /// false when nothing is waiting.
    /// </summary>
    bool TryReceive(Span<byte> buffer, out ReceivedPacket packet);

    /// <summary>Closes the connection after pending reliable packets are sent.</summary>
    void Disconnect(int peerId);
}
