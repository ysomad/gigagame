using Game.Client;
using Game.Combat.Pickups;
using Game.Net.LinkSim;
using Game.Net.Messages;
using Game.Net.Transport;
using Game.Server;
using Game.Simulation;

namespace Game.Tests.Fakes;

/// <summary>
/// A server and clients over in-memory transports, stepped one tick at a time in simulated time. Clients take
/// turns at the bodies: the first plays the first <see cref="BodyId"/>, the second the next.
/// </summary>
public sealed class MatchHarness
{
    public const uint MatchSeed = 7;

    private readonly MemoryTransport _serverTransport = new();
    private readonly ClientSession[] _clients;
    private readonly PlayerInput[] _inputs;

    /// <param name="pickups">Weapons lying on the map; none by default.</param>
    public MatchHarness(int clientCount, LinkConditions? conditions, WeaponPickup[]? pickups = null)
    {
        var world = TestMaps.Arena();
        Server = new ServerSession(
            _serverTransport, Time, world, TestMaps.ArenaName, MatchSeed, TestMaps.ArenaSpawns(), pickups);
        _clients = new ClientSession[clientCount];
        _inputs = new PlayerInput[clientCount];
        Switches = new SwitchableTransport[clientCount];
        for (var i = 0; i < clientCount; i++)
        {
            var memory = new MemoryTransport();
            MemoryTransport.Link(_serverTransport, memory);
            ITransport transport = memory;
            if (conditions is LinkConditions link)
            {
                transport = new LaggedTransport(memory, Time, new SeededRandom((ulong)(i + 1)), link);
            }

            Switches[i] = new SwitchableTransport(transport);
            _clients[i] = new ClientSession(Switches[i], Time, world, $"bot{i}", BodyOf(i));
        }
    }

    public ManualTimeSource Time { get; } = new();

    public ServerSession Server { get; }

    public SwitchableTransport[] Switches { get; }

    public static BodyId BodyOf(int client) => (BodyId)(client % ((int)HelloMessage.LastBody + 1));

    public ClientSession Client(int index) => _clients[index];

    public void SetInput(
        int client,
        sbyte forward,
        sbyte right,
        ushort yaw,
        InputButtons buttons = InputButtons.None)
    {
        _inputs[client] = new PlayerInput(0, forward, right, yaw, 0, buttons);
    }

    /// <summary>Any input; its tick is ignored, the client stamps its own.</summary>
    public void SetInput(int client, in PlayerInput input)
    {
        _inputs[client] = input;
    }

    public void Step()
    {
        Time.NowSeconds += SimulationRate.TickDt;
        Server.Tick();
        UpdateClients();
    }

    /// <summary>The client half of <see cref="Step"/>, for callers that time the server tick alone.</summary>
    public void UpdateClients()
    {
        for (var i = 0; i < _clients.Length; i++)
        {
            _clients[i].Update(SimulationRate.TickDt, _inputs[i]);

            // The test map is always loaded: play as soon as welcomed.
            _clients[i].StartPlaying();
        }
    }

    public void RunSeconds(double seconds)
    {
        var ticks = (int)(seconds * SimulationRate.TicksPerSecond);
        for (var i = 0; i < ticks; i++)
        {
            Step();
        }
    }

    /// <summary>Every client presses the use key a moment, then lets go: takes a weapon lying in reach.</summary>
    public void PressUseAll()
    {
        for (var i = 0; i < _inputs.Length; i++)
        {
            _inputs[i] = WithButtons(_inputs[i], _inputs[i].Buttons | InputButtons.Use);
        }

        RunSeconds(0.1);
        for (var i = 0; i < _inputs.Length; i++)
        {
            _inputs[i] = WithButtons(_inputs[i], _inputs[i].Buttons & ~InputButtons.Use);
        }

        RunSeconds(0.4);
    }

    private static PlayerInput WithButtons(in PlayerInput input, InputButtons buttons) =>
        new(input.Tick, input.Forward, input.Right, input.Yaw, input.Pitch, buttons, input.ViewDelay);
}
