using Game.Net.Players;
using Game.Net.Protocol;
using Game.Simulation;

namespace Game.Net.Messages;

/// <summary>
/// Client to server, reliable: the first packet. The protocol version comes first and keeps its layout
/// across versions, so any server can refuse any client. The tuning hash, the player's name and the body
/// they play as follow.
/// </summary>
public static class HelloMessage
{
    /// <summary>
    /// The highest <see cref="BodyId"/> on the wire; <see cref="PlayerInfoMessage"/> sends it in the same range.
    /// </summary>
    public const BodyId LastBody = BodyId.Female;

    public static void Write(
        ref BitWriter writer, int protocolVersion, uint tuningHash, string playerName, BodyId body)
    {
        MessageHeader.Write(ref writer, MessageType.Hello);
        writer.WriteBits((uint)protocolVersion, ProtocolVersion.Bits);
        writer.WriteBits(tuningHash, 32);
        PlayerName.Write(ref writer, playerName);
        writer.WriteRanged((int)body, 0, (int)LastBody);
    }

    /// <summary>The version only; read the rest with <see cref="TryReadRest"/> once the version matches.</summary>
    public static bool TryReadVersion(ref BitReader reader, out int protocolVersion)
    {
        protocolVersion = (int)reader.ReadBits(ProtocolVersion.Bits);
        return !reader.HasError;
    }

    public static bool TryReadRest(ref BitReader reader, out uint tuningHash, out string playerName, out BodyId body)
    {
        tuningHash = reader.ReadBits(32);
        playerName = PlayerName.Read(ref reader);
        body = (BodyId)reader.ReadRanged(0, (int)LastBody);
        return !reader.HasError;
    }
}
