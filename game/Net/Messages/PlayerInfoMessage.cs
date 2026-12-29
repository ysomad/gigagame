using Game.Assets;
using Game.Audio;
using Game.Net.Players;
using Game.Net.Protocol;
using Game.Simulation;

namespace Game.Net.Messages;

/// <summary>
/// Server to client, reliable: a player's slot and <see cref="PlayerInfo"/>, sent when they join and to every
/// newcomer.
/// </summary>
public static class PlayerInfoMessage
{
    public static void Write(ref BitWriter writer, int slot, in PlayerInfo info)
    {
        MessageHeader.Write(ref writer, MessageType.PlayerInfo);
        writer.WriteRanged(slot, 0, MatchLimits.MaxPlayers - 1);
        writer.WriteRanged(info.EntityId, 0, MatchLimits.MaxEntityId);
        PlayerName.Write(ref writer, info.Name);
        writer.WriteRanged((int)info.Body, 0, (int)HelloMessage.LastBody);
        writer.WriteRanged(info.DeathVoice, 0, DeathVoices.MaxVoices - 1);
        writer.WriteRanged(info.Color, 0, PlayerColors.MaxColors - 1);
    }

    /// <summary>Allocates the name: once per player.</summary>
    public static bool TryRead(ref BitReader reader, out int slot, out PlayerInfo info)
    {
        slot = reader.ReadRanged(0, MatchLimits.MaxPlayers - 1);
        var entityId = reader.ReadRanged(0, MatchLimits.MaxEntityId);
        var name = PlayerName.Read(ref reader);
        var body = (BodyId)reader.ReadRanged(0, (int)HelloMessage.LastBody);
        var deathVoice = reader.ReadRanged(0, DeathVoices.MaxVoices - 1);
        var color = reader.ReadRanged(0, PlayerColors.MaxColors - 1);
        info = new PlayerInfo(entityId, name, body, deathVoice, color);
        return !reader.HasError && entityId != 0 && deathVoice < DeathVoices.Count && color < PlayerColors.Count;
    }
}
