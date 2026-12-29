namespace Game.Net;

public static class PacketLimits
{
    /// <summary>Stays under a typical MTU so packets are never fragmented.</summary>
    public const int MaxPacketBytes = 1200;
}
