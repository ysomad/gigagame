namespace Game.Net;

/// <summary>Server to client, reliable: a player's name, sent when they join and to every newcomer.</summary>
public static class PlayerInfoMessage
{
    public static void Write(ref BitWriter writer, int entityId, string name)
    {
        MessageHeader.Write(ref writer, MessageType.PlayerInfo);
        writer.WriteRanged(entityId, 0, Simulation.MatchLimits.MaxEntityId);
        PlayerName.Write(ref writer, name);
    }

    public static bool TryRead(ref BitReader reader, out int entityId, out string name)
    {
        entityId = reader.ReadRanged(0, Simulation.MatchLimits.MaxEntityId);
        name = PlayerName.Read(ref reader);
        return !reader.HasError;
    }
}
