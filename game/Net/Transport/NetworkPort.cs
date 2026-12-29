namespace Game.Net.Transport;

/// <summary>The UDP port a server listens on and a client connects to.</summary>
public static class NetworkPort
{
    public const int Default = 27015;

    /// <summary>Listen on every address.</summary>
    public const string AnyAddress = "*";
    private const int Min = 1;
    private const int Max = ushort.MaxValue;

    public static bool IsValid(int port) => port is >= Min and <= Max;

    /// <summary><see cref="AnyAddress"/> or an IP address literal, the form ENet binds to.</summary>
    public static bool IsValidAddress(string address) =>
        address == AnyAddress || System.Net.IPAddress.TryParse(address, out _);
}
