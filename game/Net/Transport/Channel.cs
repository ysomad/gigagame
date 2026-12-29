namespace Game.Net.Transport;

public enum Channel : byte
{
    /// <summary>Inputs and snapshots.</summary>
    Unreliable,

    /// <summary>Events, lobby, chat.</summary>
    Reliable,
}
