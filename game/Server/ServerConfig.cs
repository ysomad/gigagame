using Game.Maps;
using Game.Net.LinkSim;
using Game.Net.Transport;

using System.Globalization;

namespace Game.Server;

/// <summary>
/// How a dedicated server runs; <see cref="ServerConfigFile"/> reads it from <c>dev.cfg</c> in development or
/// <c>local.cfg</c> when hosting. The defaults are hosting's.
/// </summary>
public sealed class ServerConfig
{
    /// <summary>Development's defaults: this machine only, on the development port.</summary>
    public static ServerConfig Development => new() { Address = NetworkPort.Loopback, Port = NetworkPort.Development };

    public int Port { get; init; } = NetworkPort.Default;

    /// <summary>Local address to listen on, or <see cref="NetworkPort.AnyAddress"/> for all.</summary>
    public string Address { get; init; } = NetworkPort.AnyAddress;

    /// <summary>The map played: a scene name in res://Maps/.</summary>
    public string Map { get; init; } = MapList.Default;

    /// <summary>Added to every client's link, to test netcode from the server side. None by default.</summary>
    public SimulatedNetwork SimulatedNetwork { get; init; }

    /// <summary>
    /// Why the server cannot run with these values, or null when it can. Whether <see cref="Map"/> exists is
    /// checked once the engine runs.
    /// </summary>
    public string? WhyInvalid()
    {
        if (!NetworkPort.IsValid(Port))
        {
            return "port is not 1 to 65535: " + Port.ToString(CultureInfo.InvariantCulture);
        }

        if (!NetworkPort.IsValidAddress(Address))
        {
            return "address is not \"" + NetworkPort.AnyAddress + "\" or an IP address: \"" + Address + "\"";
        }

        if (!MapName.IsValid(Map))
        {
            return "map is not a map name (ASCII letters and digits): \"" + Map + "\"";
        }

        return SimulatedNetwork.WhyInvalid();
    }
}
