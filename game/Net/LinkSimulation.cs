using Game.Simulation;

using Godot;

namespace Game.Net;

/// <summary>Wraps a transport in the bad-network simulator when the launch options ask for one.</summary>
public static class LinkSimulation
{
    /// <summary>Seeds only the simulator, never the simulation.</summary>
    private const ulong Seed = 1;

    public static ITransport Wrap(ITransport transport, LaunchOptions options)
    {
        if (!options.SimulatesBadNetwork)
        {
            return transport;
        }

        GD.Print(
            "simulating ", options.SimulatedPingMilliseconds, " ms ping, ", options.SimulatedJitterMilliseconds,
            " ms jitter, ", options.SimulatedLossPercent, "% loss");
        return new LaggedTransport(transport, new GodotTimeSource(), new SeededRandom(Seed), options.SimulatedLink);
    }
}
