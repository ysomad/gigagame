using Game.Net.Transport;
using Game.Simulation;

using Godot;

namespace Game.Net.LinkSim;

/// <summary>Wraps a transport in the bad-network simulator when one is asked for.</summary>
public static class LinkSimulation
{
    /// <summary>Seeds only the simulator, never the simulation.</summary>
    private const ulong Seed = 1;

    public static ITransport Wrap(ITransport transport, SimulatedNetwork network)
    {
        if (!network.IsActive)
        {
            return transport;
        }

        GD.Print(
            "simulating ", network.PingMilliseconds, " ms ping, ", network.JitterMilliseconds, " ms jitter, ",
            network.LossPercent, "% loss");
        return new LaggedTransport(transport, new GodotTimeSource(), new SeededRandom(Seed), network.Link);
    }
}
