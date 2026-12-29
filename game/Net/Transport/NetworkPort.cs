namespace Game.Net.Transport;

/// <summary>The UDP port a server listens on and a client connects to.</summary>
public static class NetworkPort
{
    public const int Default = 27015;
    private const int Min = 1;
    private const int Max = ushort.MaxValue;

    public static bool IsValid(int port) => port is >= Min and <= Max;
}
