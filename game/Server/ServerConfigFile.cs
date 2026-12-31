using Game.Net.LinkSim;

using System.Collections.Generic;
using System.Globalization;

using Godot;

namespace Game.Server;

/// <summary>
/// Reads <see cref="ServerConfig"/> from a file: <c>dev.cfg</c> in the project folder in an editor run (development,
/// this machine only, <see cref="NetworkPort.Development"/>), <c>local.cfg</c> next to the executable in an export
/// (hosting, every address, <see cref="NetworkPort.Default"/>), or where <c>--config PATH</c> says. A missing file is
/// written with its defaults.
/// </summary>
public static class ServerConfigFile
{
    public const string DevelopmentFileName = "dev.cfg";
    public const string HostingFileName = "local.cfg";
    private const string EditorFeature = "editor";
    private const string ServerSection = "server";
    private const string PortKey = "port";
    private const string AddressKey = "address";
    private const string MapKey = "map";
    private const string SimulationSection = "network_simulation";
    private const string PingKey = "ping_ms";
    private const string JitterKey = "jitter_ms";
    private const string LossKey = "loss_percent";

    private static readonly Dictionary<string, string[]> KnownKeys = new()
    {
        [ServerSection] = new[] { PortKey, AddressKey, MapKey },
        [SimulationSection] = new[] { PingKey, JitterKey, LossKey },
    };

    public static string DefaultPath() =>
        OS.HasFeature(EditorFeature)
            ? ProjectSettings.GlobalizePath("res://" + DevelopmentFileName)
            : OS.GetExecutablePath().GetBaseDir().PathJoin(HostingFileName);

    /// <summary>
    /// What a file leaves out, and a missing one is written with: development's for a <c>dev.cfg</c>, hosting's for
    /// any other.
    /// </summary>
    public static ServerConfig DefaultsFor(string path) =>
        path.GetFile() == DevelopmentFileName ? ServerConfig.Development : new ServerConfig();

    /// <summary>Why <paramref name="path"/> gives no config, or null with it in <paramref name="config"/>.</summary>
    public static string? WhyNotLoaded(string path, out ServerConfig config)
    {
        config = DefaultsFor(path);
        if (!FileAccess.FileExists(path))
        {
            WriteDefaults(path, config);
            return null;
        }

        var file = new ConfigFile();
        var error = file.Load(path);
        if (error != Error.Ok)
        {
            return "cannot read " + path + ": " + error + " (strings need quotes: map=\"Boxyard\")";
        }

        if (WhyUnknownKey(file) is { } unknown)
        {
            return path + ": " + unknown;
        }

        config = new ServerConfig
        {
            Port = file.GetValue(ServerSection, PortKey, config.Port).AsInt32(),
            Address = file.GetValue(ServerSection, AddressKey, config.Address).AsString(),
            Map = file.GetValue(ServerSection, MapKey, config.Map).AsString(),
            SimulatedNetwork = new SimulatedNetwork(
                file.GetValue(SimulationSection, PingKey, 0).AsInt32(),
                file.GetValue(SimulationSection, JitterKey, 0).AsInt32(),
                file.GetValue(SimulationSection, LossKey, 0f).AsSingle()),
        };
        return config.WhyInvalid() is { } invalid ? path + ": " + invalid : null;
    }

    /// <summary>A typo would otherwise be ignored and its setting silently left at the default.</summary>
    private static string? WhyUnknownKey(ConfigFile file)
    {
        foreach (var section in file.GetSections())
        {
            if (!KnownKeys.TryGetValue(section, out var keys))
            {
                return "unknown section [" + section + "]";
            }

            foreach (var key in file.GetSectionKeys(section))
            {
                if (System.Array.IndexOf(keys, key) < 0)
                {
                    return "unknown key " + key + " in [" + section + "]";
                }
            }
        }

        return null;
    }

    /// <summary>Best effort: a read-only folder only costs the template, the server still runs.</summary>
    private static void WriteDefaults(string path, ServerConfig defaults)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (file == null)
        {
            GD.PrintErr("no ", path, " and cannot write one (", FileAccess.GetOpenError(), "); using defaults");
            return;
        }

        file.StoreString(DefaultText(defaults));
        GD.Print("wrote ", path, " with the defaults");
    }

    private static string DefaultText(ServerConfig defaults)
    {
        var simulated = defaults.SimulatedNetwork;
        return "; Dedicated server settings. Read once at start; restart the server after a change.\n"
            + "; Strings need quotes.\n\n"
            + "[" + ServerSection + "]\n\n"
            + "; UDP port to listen on, 1 to 65535.\n"
            + PortKey + "=" + Invariant(defaults.Port) + "\n"
            + "; Local IP address to listen on, \"*\" for all. One address, such as the LAN one, sends replies\n"
            + "; out through its interface, past a full-tunnel VPN.\n"
            + AddressKey + "=\"" + defaults.Address + "\"\n"
            + "; Map played: a scene name in res://Maps/.\n"
            + MapKey + "=\"" + defaults.Map + "\"\n\n"
            + "[" + SimulationSection + "]\n\n"
            + "; A bad network added to every client's link, to test netcode. 0 is off.\n"
            + PingKey + "=" + Invariant(simulated.PingMilliseconds) + "\n"
            + JitterKey + "=" + Invariant(simulated.JitterMilliseconds) + "\n"
            + LossKey + "=" + Invariant(simulated.LossPercent) + "\n";
    }

    private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Invariant(float value) => value.ToString(CultureInfo.InvariantCulture);
}
