using Game.Simulation;

namespace Game.Players;

/// <summary>
/// What a player keeps from joining to leaving: sent once (<c>PlayerInfoMessage</c>), not in every snapshot.
/// </summary>
/// <param name="DeathVoice">Index into <c>Game.Audio.DeathVoices</c>.</param>
/// <param name="Color">Index into <see cref="PlayerColors"/>, nobody else's in the match.</param>
public readonly record struct PlayerInfo(int EntityId, string Name, BodyId Body, int DeathVoice, int Color);
