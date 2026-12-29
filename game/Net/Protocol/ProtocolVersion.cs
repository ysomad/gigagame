using Game.Net.Messages;

namespace Game.Net.Protocol;

/// <summary>Checked on connect. Bump on any change to a packet layout.</summary>
public static class ProtocolVersion
{
    public const int Current = 21;

    /// <summary>Wire size of the version in <see cref="HelloMessage"/>; never changes.</summary>
    public const int Bits = 16;
}
