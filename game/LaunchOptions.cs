using System;
using System.Globalization;

using Game.Net.LinkSim;
using Game.Net.Transport;
using Game.Players;
using Game.Server;
using Game.Simulation;

using Godot;

namespace Game;

/// <summary>
/// Command-line options after <c>--</c>: role, and for a client the address and the simulated bad network.
/// A dedicated server takes only <c>--config PATH</c>; everything else is in its config file
/// (<see cref="ServerConfigFile"/>).
/// </summary>
public sealed class LaunchOptions
{
    private const string DedicatedServerFeature = "dedicated_server";

    /// <summary>Present when run with the editor binary (F5, <c>godot-mono --path game</c>); not in exports.</summary>
    private const string EditorFeature = "editor";
    public const string DefaultHost = "127.0.0.1";

    public bool IsServer { get; private set; }

    /// <summary>
    /// A development run with no role or address given: the client also starts a server in the same
    /// process if none is listening yet, so F5 alone is playable. Exported games never host.
    /// </summary>
    public bool StartsLocalServer => IsEditorRun && !IsServer && !HasHost && !RunsTool;

    /// <summary>A development check or bake: editor binary only, never in an exported game.</summary>
    private bool RunsTool => IsPhysicsCheck || IsPoseCheck || IsWeaponSetupCheck || IsMapCheck || IsWeaponIconBake;

    /// <summary>Skip the connect screen: an address was given, or this is a development run.</summary>
    public bool ConnectsAtOnce => HasHost || StartsLocalServer;

    /// <summary>Overrides the saved name, to tell several local clients apart.</summary>
    public string? PlayerName { get; private set; }

    /// <summary>A development run with no <c>--name</c>: each run joins under a new random name.</summary>
    public bool RandomizesName => IsEditorRun && PlayerName == null && !IsServer;

    /// <summary>Overrides the saved body (<c>--body Male|Female</c>), to test both from one machine.</summary>
    public BodyId? Body { get; private set; }

    private bool IsEditorRun { get; set; }

    private bool HasHost { get; set; }

    /// <summary>Check the Jolt adapter against the analytic world, print, quit with 1 on failure.</summary>
    public bool IsPhysicsCheck { get; private set; }

    /// <summary>Check the drawn body against the hitbox poses, print, quit with 1 on failure.</summary>
    public bool IsPoseCheck { get; private set; }

    /// <summary>
    /// Check every gun's viewmodel and worldmodel and where they put the hands, print, quit with 1 on failure.
    /// </summary>
    public bool IsWeaponSetupCheck { get; private set; }

    /// <summary>Check every map's spawns and pickups against its geometry, print, quit with 1 on failure.</summary>
    public bool IsMapCheck { get; private set; }

    /// <summary>Bake the weapon icons from the models (the build runs it), quit with 1 on failure.</summary>
    public bool IsWeaponIconBake { get; private set; }

    /// <summary>Debug builds: start with the debug overlay shown, as if F3 was pressed.</summary>
    public bool ShowsDebugOverlay { get; private set; }

    public string Host { get; private set; } = DefaultHost;

    /// <summary>
    /// The port the client connects to, <see cref="NetworkPort.Development"/> in an editor run unless given; a local
    /// development server listens on it too.
    /// </summary>
    public int Port { get; private set; } = NetworkPort.Default;

    /// <summary>The client's bad network; a dedicated server's is in its config.</summary>
    public SimulatedNetwork SimulatedNetwork { get; private set; }

    /// <summary>The server's config file, when not the default one (<see cref="ServerConfigFile"/>).</summary>
    public string? ConfigPath { get; private set; }

    /// <summary>A client-only option given, refused on a dedicated server, which reads its config.</summary>
    private string? ClientOption { get; set; }

    /// <summary>
    /// <c>--server</c>, <c>--config PATH</c>, <c>--physics-check</c>, <c>--pose-check</c>, <c>--weapon-setup-check</c>,
    /// <c>--map-check</c>, <c>--bake-weapon-icons</c>, <c>--connect HOST</c>,
    /// <c>--port N</c>, <c>--sim-ping MS</c>, <c>--sim-jitter MS</c>, <c>--sim-loss PERCENT</c>,
    /// <c>--debug-overlay</c>, <c>--name NAME</c>, <c>--body Male|Female</c>.
    /// </summary>
    public static LaunchOptions Parse(string[] arguments, bool hasDedicatedServerFeature, bool isEditorRun)
    {
        var options = new LaunchOptions
        {
            IsServer = hasDedicatedServerFeature,
            IsEditorRun = isEditorRun,
            Port = isEditorRun ? NetworkPort.Development : NetworkPort.Default,
        };
        options.ParseArguments(arguments);
        if (options.RunsTool && !isEditorRun)
        {
            throw new ArgumentException("checks and bakes run only with the editor binary");
        }

        if (options.IsServer && options.ClientOption != null)
        {
            throw new ArgumentException(
                $"{options.ClientOption} is a client option; a server reads its config file (--config PATH)");
        }

        return options;
    }

    private void ParseArguments(string[] arguments)
    {
        for (var i = 0; i < arguments.Length; i++)
        {
            var value = i + 1 < arguments.Length ? arguments[i + 1] : string.Empty;
            switch (arguments[i])
            {
                case "--server":
                    IsServer = true;
                    continue;
                case "--physics-check":
                    IsPhysicsCheck = true;
                    continue;
                case "--pose-check":
                    IsPoseCheck = true;
                    continue;
                case "--weapon-setup-check":
                    IsWeaponSetupCheck = true;
                    continue;
                case "--map-check":
                    IsMapCheck = true;
                    continue;
                case "--bake-weapon-icons":
                    IsWeaponIconBake = true;
                    continue;
                case "--debug-overlay":
                    ShowsDebugOverlay = true;
                    continue;
                case "--config":
                    ConfigPath = value;
                    break;
                case "--connect":
                    Host = value;
                    HasHost = true;
                    break;
                case "--name":
                    PlayerName = value;
                    break;
                case "--body":
                    Body = Enum.Parse<BodyId>(value, ignoreCase: true);
                    break;
                case "--port":
                    Port = ParseInt(value);
                    break;
                case "--sim-ping":
                    SimulatedNetwork = SimulatedNetwork with { PingMilliseconds = ParseInt(value) };
                    break;
                case "--sim-jitter":
                    SimulatedNetwork = SimulatedNetwork with { JitterMilliseconds = ParseInt(value) };
                    break;
                case "--sim-loss":
                    SimulatedNetwork = SimulatedNetwork with
                    {
                        LossPercent = float.Parse(value, CultureInfo.InvariantCulture),
                    };
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {arguments[i]}");
            }

            if (arguments[i] != "--config")
            {
                ClientOption ??= arguments[i];
            }

            i++;
        }
    }

    private static int ParseInt(string value) => int.Parse(value, CultureInfo.InvariantCulture);

    public static LaunchOptions FromProcess() =>
        Parse(OS.GetCmdlineUserArgs(), OS.HasFeature(DedicatedServerFeature), OS.HasFeature(EditorFeature));
}
