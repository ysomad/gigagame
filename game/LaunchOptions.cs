using Game.Maps;
using Game.Net;
using Game.Simulation;

using System;
using System.Globalization;

using Godot;

namespace Game;

/// <summary>Command-line options after <c>--</c>: role, address and the simulated bad network.</summary>
public sealed class LaunchOptions
{
    private const string DedicatedServerFeature = "dedicated_server";

    /// <summary>Present when run with the editor binary (F5, <c>godot-mono --path game</c>); not in exports.</summary>
    private const string EditorFeature = "editor";
    public const int DefaultPort = 27015;
    public const string DefaultHost = "127.0.0.1";

    public bool IsServer { get; private set; }

    /// <summary>
    /// A development run with no role or address given: the client also starts a server in the same
    /// process if none is listening yet, so F5 alone is playable. Exported games never host.
    /// </summary>
    public bool StartsLocalServer => IsEditorRun && !IsServer && !HasHost && !IsPhysicsCheck && !IsPoseCheck;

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

    /// <summary>Debug builds: start with the debug overlay shown, as if F3 was pressed.</summary>
    public bool ShowsDebugOverlay { get; private set; }

    public string Host { get; private set; } = DefaultHost;

    /// <summary>The map a server started here plays: <c>--map NAME</c>, a scene name in res://Maps/.</summary>
    public string Map { get; private set; } = MapList.Default;

    public int Port { get; private set; } = DefaultPort;

    public int SimulatedPingMilliseconds { get; private set; }

    public int SimulatedJitterMilliseconds { get; private set; }

    public float SimulatedLossPercent { get; private set; }

    public bool SimulatesBadNetwork =>
        SimulatedPingMilliseconds > 0 || SimulatedJitterMilliseconds > 0 || SimulatedLossPercent > 0;

    public LinkConditions SimulatedLink =>
        LinkConditions.FromPing(SimulatedPingMilliseconds, SimulatedJitterMilliseconds, SimulatedLossPercent);

    /// <summary>
    /// <c>--server</c>, <c>--physics-check</c>, <c>--pose-check</c>, <c>--connect HOST</c>, <c>--port N</c>,
    /// <c>--sim-ping MS</c>, <c>--sim-jitter MS</c>, <c>--sim-loss PERCENT</c>, <c>--debug-overlay</c>,
    /// <c>--name NAME</c>, <c>--body Male|Female</c>, <c>--map NAME</c>.
    /// </summary>
    public static LaunchOptions Parse(string[] arguments, bool hasDedicatedServerFeature, bool isEditorRun)
    {
        var options = new LaunchOptions { IsServer = hasDedicatedServerFeature, IsEditorRun = isEditorRun };
        for (var i = 0; i < arguments.Length; i++)
        {
            var value = i + 1 < arguments.Length ? arguments[i + 1] : string.Empty;
            switch (arguments[i])
            {
                case "--server":
                    options.IsServer = true;
                    continue;
                case "--physics-check":
                    options.IsPhysicsCheck = true;
                    continue;
                case "--pose-check":
                    options.IsPoseCheck = true;
                    continue;
                case "--debug-overlay":
                    options.ShowsDebugOverlay = true;
                    continue;
                case "--connect":
                    options.Host = value;
                    options.HasHost = true;
                    break;
                case "--name":
                    options.PlayerName = value;
                    break;
                case "--body":
                    options.Body = Enum.Parse<BodyId>(value, ignoreCase: true);
                    break;
                case "--map":
                    options.Map = value;
                    break;
                case "--port":
                    options.Port = int.Parse(value, CultureInfo.InvariantCulture);
                    break;
                case "--sim-ping":
                    options.SimulatedPingMilliseconds = int.Parse(value, CultureInfo.InvariantCulture);
                    break;
                case "--sim-jitter":
                    options.SimulatedJitterMilliseconds = int.Parse(value, CultureInfo.InvariantCulture);
                    break;
                case "--sim-loss":
                    options.SimulatedLossPercent = float.Parse(value, CultureInfo.InvariantCulture);
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {arguments[i]}");
            }

            i++;
        }

        return options;
    }

    public static LaunchOptions FromProcess() =>
        Parse(OS.GetCmdlineUserArgs(), OS.HasFeature(DedicatedServerFeature), OS.HasFeature(EditorFeature));
}
