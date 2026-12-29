namespace Game.Combat.Scores;

/// <summary>One player's line on the scoreboard, as the server counts it.</summary>
public readonly record struct ScoreRow(int EntityId, int Kills, int Deaths, int Assists, int PingMilliseconds);
