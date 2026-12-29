using Game.Simulation;

using System;

namespace Game.Net.Players;

/// <summary>
/// The client's <see cref="PlayerInfo"/> by server slot. Snapshots name a player by slot and the low bits of the
/// entity id (<see cref="IdCheckMask"/>): a slot whose new player's info is still on its way is not mistaken for
/// the one who left it.
/// </summary>
public sealed class PlayerRoster
{
    /// <summary>The entity id bits a snapshot sends next to the slot.</summary>
    public const int IdCheckBits = 2;

    public const int IdCheckMask = (1 << IdCheckBits) - 1;

    private readonly PlayerInfo[] _bySlot = new PlayerInfo[MatchLimits.MaxPlayers];

    public void Set(int slot, in PlayerInfo info)
    {
        _bySlot[slot] = info;
    }

    /// <summary>
    /// The player in <paramref name="slot"/>, if their info came and their id ends in <paramref name="idCheck"/>.
    /// </summary>
    public bool TryResolve(int slot, int idCheck, out PlayerInfo info)
    {
        info = _bySlot[slot];
        return info.EntityId != 0 && (info.EntityId & IdCheckMask) == idCheck;
    }

    /// <summary>The player with this id, also after they left until someone takes their slot.</summary>
    public bool TryFind(int entityId, out PlayerInfo info)
    {
        foreach (var candidate in _bySlot.AsSpan())
        {
            if (candidate.EntityId == entityId && entityId != 0)
            {
                info = candidate;
                return true;
            }
        }

        info = default;
        return false;
    }
}
