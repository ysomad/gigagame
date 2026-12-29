using Game.Combat;
using Game.Combat.Scores;
using Game.Net.Protocol;
using Game.Simulation;

using System;

namespace Game.Net.Messages;

/// <summary>
/// Server to client, reliable: every player's kills, deaths, assists and ping. Sent whole when a score changes
/// (a kill, someone joining or leaving) and when pings have moved; never per tick.
/// </summary>
public static class ScoreboardMessage
{
    /// <summary>Counts above this are sent as this.</summary>
    public const int MaxScore = 1023;

    /// <summary>Pings above this are sent as this.</summary>
    public const int MaxPingMilliseconds = 999;

    public static void Write(ref BitWriter writer, ReadOnlySpan<ScoreRow> rows)
    {
        MessageHeader.Write(ref writer, MessageType.Scoreboard);
        writer.WriteRanged(rows.Length, 0, MatchLimits.MaxPlayers);
        for (var i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            writer.WriteRanged(row.EntityId, 0, MatchLimits.MaxEntityId);
            writer.WriteRanged(row.Kills, 0, MaxScore);
            writer.WriteRanged(row.Deaths, 0, MaxScore);
            writer.WriteRanged(row.Assists, 0, MaxScore);
            writer.WriteRanged(row.PingMilliseconds, 0, MaxPingMilliseconds);
        }
    }

    /// <summary>Fills <paramref name="rows"/> (at least <see cref="MatchLimits.MaxPlayers"/> long).</summary>
    public static bool TryRead(ref BitReader reader, Span<ScoreRow> rows, out int count)
    {
        count = reader.ReadRanged(0, MatchLimits.MaxPlayers);
        for (var i = 0; i < count; i++)
        {
            rows[i] = new ScoreRow(
                reader.ReadRanged(0, MatchLimits.MaxEntityId),
                reader.ReadRanged(0, MaxScore),
                reader.ReadRanged(0, MaxScore),
                reader.ReadRanged(0, MaxScore),
                reader.ReadRanged(0, MaxPingMilliseconds));
        }

        return !reader.HasError;
    }
}
