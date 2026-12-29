using Game.Combat;
using Game.Net;
using Game.Simulation;

namespace Game.Server;

/// <summary>Server-side record of one connected player. Reused between players.</summary>
public sealed class ClientSlot
{
    /// <summary>Two seconds of inputs; more than <see cref="InputRules.MaxInputLeadTicks"/>.</summary>
    private const int InputCapacity = SimulationRate.TicksPerSecond * 2;

    public bool IsPlaying { get; private set; }

    public int PeerId { get; private set; }

    public string Name { get; private set; } = PlayerName.Fallback;

    /// <summary>Inputs by tick, their view delay already checked.</summary>
    public TickBuffer<PlayerInput> Inputs { get; } = new(InputCapacity);

    /// <summary>Input of the last simulated tick; repeated when the next one is missing.</summary>
    public PlayerInput LastInput { get; set; }

    /// <summary>Newest input tick received, capped at the accepted lead; null before the first input.</summary>
    public long? NewestInputTick { get; set; }

    /// <summary>The server's own guess of how far behind this client draws others, in ticks.</summary>
    public double ViewDelayEstimateTicks { get; set; }

    /// <summary>
    /// The spawn this player last came in at, never picked twice in a row (<see cref="SpawnPicker"/>).
    /// </summary>
    public int LastSpawn { get; set; } = SpawnPicker.NoSpawn;

    public void Start(int peerId, string name)
    {
        IsPlaying = true;
        PeerId = peerId;
        Name = name;
        Inputs.Clear();
        LastInput = default;
        NewestInputTick = null;
        ViewDelayEstimateTicks = 0;
        LastSpawn = SpawnPicker.NoSpawn;
    }

    public void Stop()
    {
        IsPlaying = false;
    }
}
