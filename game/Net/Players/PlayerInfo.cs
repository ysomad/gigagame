using Game.Net.Messages;
using Game.Simulation;

namespace Game.Net.Players;

/// <summary>
/// What a player keeps from joining to leaving: sent once (<see cref="PlayerInfoMessage"/>), not in every snapshot.
/// </summary>
/// <param name="DeathVoice">Index into <c>Game.Audio.DeathVoices</c>.</param>
/// <param name="Color">Index into <c>Game.Assets.PlayerColors</c>, nobody else's in the match.</param>
public readonly record struct PlayerInfo(int EntityId, string Name, BodyId Body, int DeathVoice, int Color);
