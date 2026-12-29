namespace Game.Net.Transport;

/// <summary>A packet or a connection event from a peer.</summary>
public readonly struct ReceivedPacket
{
    public ReceivedPacket(TransportEventKind kind, int peerId, Channel channel, int length)
    {
        Kind = kind;
        PeerId = peerId;
        Channel = channel;
        Length = length;
    }

    public TransportEventKind Kind { get; }

    public int PeerId { get; }

    public Channel Channel { get; }

    /// <summary>Bytes written into the caller's buffer; 0 for connection events.</summary>
    public int Length { get; }
}
