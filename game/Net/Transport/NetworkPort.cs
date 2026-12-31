namespace Game.Net.Transport;

/// <summary>The UDP port a server listens on and a client connects to.</summary>
public static class NetworkPort
{
    /// <summary>Where hosted servers listen and exported clients connect.</summary>
    public const int Default = 27015;

    /// <summary>
    /// Development runs from the editor binary, apart from <see cref="Default"/> so a hosted server on the same
    /// machine never meets them.
    /// </summary>
    public const int Development = 27016;

    /// <summary>Listen on every address.</summary>
    public const string AnyAddress = "*";

    /// <summary>This machine only: development servers take no one from outside.</summary>
    public const string Loopback = "127.0.0.1";
    private const int Min = 1;
    private const int Max = ushort.MaxValue;

    public static bool IsValid(int port) => port is >= Min and <= Max;

    /// <summary><see cref="AnyAddress"/> or an IP address literal, the form ENet binds to.</summary>
    public static bool IsValidAddress(string address) =>
        address == AnyAddress || System.Net.IPAddress.TryParse(address, out _);
}
