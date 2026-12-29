using Game.Net.Messages;
using Game.Net.Players;

namespace Game.Net.Protocol;

/// <summary>First field of every packet. Hello must stay first and keep its layout across versions.</summary>
public enum MessageType : byte
{
    Hello,
    Welcome,
    Rejected,
    Input,
    Snapshot,
    PlayerInfo,
    CombatEvent,
    Scoreboard,
}
