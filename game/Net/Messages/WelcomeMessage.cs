using Game.Maps;
using Game.Net.Protocol;
using Game.Simulation;

namespace Game.Net.Messages;

/// <summary>
/// Server to client, reliable: the player's entity id, the server tick, the match seed and the map to load.
/// </summary>
public static class WelcomeMessage
{
    public static void Write(ref BitWriter writer, int entityId, long serverTick, uint matchSeed, string mapName)
    {
        MessageHeader.Write(ref writer, MessageType.Welcome);
        writer.WriteRanged(entityId, 0, MatchLimits.MaxEntityId);
        writer.WriteTick(serverTick);
        writer.WriteBits(matchSeed, 32);
        MapName.Write(ref writer, mapName);
    }

    /// <summary>Allocates the map name: once per connection.</summary>
    public static bool TryRead(
        ref BitReader reader,
        out int entityId,
        out long serverTick,
        out uint matchSeed,
        out string mapName)
    {
        entityId = reader.ReadRanged(0, MatchLimits.MaxEntityId);
        serverTick = reader.ReadTick();
        matchSeed = reader.ReadBits(32);
        return MapName.TryRead(ref reader, out mapName) && !reader.HasError;
    }
}
