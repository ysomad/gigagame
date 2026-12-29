namespace Game.UI;

/// <summary>How the own player took part in a kill, which the feed marks.</summary>
public enum KillInvolvement : byte
{
    None,
    OwnKill,
    OwnDeath,
}
