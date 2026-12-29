using Game.Assets;
using Game.Client;
using Game.Combat;
using Game.Debug;
using Game.Maps;
using Game.Movement;
using Game.Net;
using Game.Physics;
using Game.Server;
using Game.Settings;
using Game.Simulation;
using Game.Tools;

using System;

using Godot;

namespace Game;

/// <summary>Composition root: reads the launch options and wires the server or the client.</summary>
public partial class Main : Node
{
    private const string MovementTuningPath = "res://Movement/MovementTuning.tres";
    private const string WeaponTuningPath = "res://Combat/WeaponTuning.tres";

    private EnetTransport? _serverEnet;

    public override async void _Ready()
    {
        var options = LaunchOptions.FromProcess();
        Tuning.Load(GD.Load<MovementTuning>(MovementTuningPath), GD.Load<WeaponTuning>(WeaponTuningPath));
        if (options.IsPhysicsCheck)
        {
            AddChild(new PhysicsCheck());
            return;
        }

        // Before any session: the hitbox poses go into the tuning hash.
        foreach (var body in Enum.GetValues<BodyId>())
        {
            if (PoseBaker.TryBake(this, body) is { } poses)
            {
                PoseBank.Use(body, poses);
            }
        }

        if (options.IsPoseCheck)
        {
            AddChild(new PoseCheck());
            return;
        }

        if (OS.IsDebugBuild())
        {
            // Must be on before meshes load, or F4's wireframe mode draws nothing.
            RenderingServer.SetDebugGenerateWireframes(true);
        }

        var maps = new MapHost { Name = "Map" };
        AddChild(maps);
        var world = new GodotPhysicsWorld(MovementSettings.AllHulls());
        AddChild(world);
        if (options.IsServer || options.StartsLocalServer)
        {
            if (!MapList.Exists(options.Map))
            {
                GD.PrintErr("no map ", options.Map, "; maps: ", string.Join(", ", MapList.All()));
                GetTree().Quit(1);
                return;
            }

            maps.Load(options.Map);
            while (!maps.IsReady(options.Map))
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
        }

        if (options.IsServer)
        {
            // Only the dedicated server is capped: frames there do nothing but run ticks, and an
            // uncapped headless loop spins a core. Clients draw as fast as they can.
            Engine.MaxFps = SimulationRate.TicksPerSecond;
            _serverEnet = EnetTransport.Listen(options.Port);
            AddServer(new CountingTransport(LinkSimulation.Wrap(_serverEnet, options)), world, maps);
            GD.Print(
                "server listening on port ", options.Port, ", map ", options.Map, ", protocol ",
                ProtocolVersion.Current);
            return;
        }

        if (options.StartsLocalServer)
        {
            StartLocalServer(options.Port, world, maps);
        }

        AddChild(new ClientRoot(world, maps, GameSettings.Load(), options));
    }

    public override void _ExitTree()
    {
        _serverEnet?.Dispose();
    }

    /// <summary>Truly random per match; the simulation then draws only from it, never from the system.</summary>
    private static uint NewMatchSeed() => (uint)System.Random.Shared.NextInt64(0, (long)uint.MaxValue + 1);

    /// <summary>Development only: a server in this process unless one already listens on the port.</summary>
    private void StartLocalServer(int port, GodotPhysicsWorld world, MapHost maps)
    {
        if (!EnetTransport.TryListen(port, out var transport) || transport == null)
        {
            GD.Print("a server already listens on port ", port, ", joining it");
            return;
        }

        _serverEnet = transport;
        AddServer(new CountingTransport(transport), world, maps);
        GD.Print("local server listening on port ", port, ", map ", maps.CurrentName);
    }

    private void AddServer(CountingTransport transport, GodotPhysicsWorld world, MapHost maps)
    {
        var map = maps.Current!;
        var session = new ServerSession(transport, world, maps.CurrentName!, NewMatchSeed(), MapSpawns.Read(map));
        var host = new ServerHost(session);
        AddChild(host);
        if (OS.IsDebugBuild())
        {
            AddChild(new ServerMonitors(host, transport));
        }
    }
}
