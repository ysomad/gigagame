namespace Game.Client;

public enum ClientState : byte
{
    Connecting,

    /// <summary>Welcomed: the host loads <see cref="ClientSession.MapName"/>, then calls StartPlaying.</summary>
    Loading,
    Playing,
    Rejected,
    Disconnected,
}
