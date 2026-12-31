using Game.Assets;
using Game.Client;
using Game.Combat.Weapons;
using Game.Debug;
using Game.Maps;
using Game.Movement;
using Game.Net.LinkSim;
using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Physics;
using Game.Server;
using Game.Settings;
using Game.Simulation;
using Game.Simulation.Poses;
using Game.Tools;
using Game.UI;

using System;

using Godot;

namespace Game;

/// <summary>Composition root: reads the launch options and server config, wires the server or the client.</summary>
public partial class Main : Node
{
    private const string MovementTuningPath = "res://Movement/MovementTuning.tres";
    private const string WeaponTuningPath = "res://Combat/Weapons/WeaponTuning.tres";

    private EnetTransport? _serverEnet;
    private ErrorLog? _errors;

    public override async void _Ready()
    {
        var options = LaunchOptions.FromProcess();
        Tuning.Load(GD.Load<MovementTuning>(MovementTuningPath), GD.Load<WeaponTuning>(WeaponTuningPath));
        if (options.IsPhysicsCheck)
        {
            AddChild(new PhysicsCheck());
            return;
        }

        if (options.IsMapCheck)
        {
            AddChild(new MapCheck());
            return;
        }

        if (options.IsWeaponIconBake)
        {
            AddChild(new WeaponIconBaker());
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

        if (options.IsWeaponSetupCheck)
        {
            AddChild(new WeaponSetupCheck());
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
            var configPath = options.ConfigPath ?? ServerConfigFile.DefaultPath();
            if (ServerConfigFile.WhyNotLoaded(configPath, out var config) is { } why)
            {
                GD.PrintErr(why);
                GetTree().Quit(1);
                return;
            }

            if (!MapList.Exists(config.Map))
            {
                GD.PrintErr("no map ", config.Map, " (", configPath, "); maps: ", string.Join(", ", MapList.All()));
                GetTree().Quit(1);
                return;
            }

            maps.Load(config.Map);
            while (!maps.IsReady(config.Map))
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }

            if (options.IsServer)
            {
                StartDedicatedServer(config, configPath, world, maps);
                return;
            }

            StartLocalServer(config.Address, options.Port, world, maps);
        }

        // Every error the client logs from here on pops up on screen as it came.
        _errors = new ErrorLog();
        OS.AddLogger(_errors);
        AddChild(new ClientRoot(world, maps, GameSettings.Load(), options));
        AddChild(ErrorDialog.Create(_errors));
    }

    public override void _ExitTree()
    {
        _serverEnet?.Dispose();
        if (_errors != null)
        {
            OS.RemoveLogger(_errors);
        }
    }

    /// <summary>Truly random per match; the simulation then draws only from it, never from the system.</summary>
    private static uint NewMatchSeed() => (uint)System.Random.Shared.NextInt64(0, (long)uint.MaxValue + 1);

    private void StartDedicatedServer(ServerConfig config, string configPath, GodotPhysicsWorld world, MapHost maps)
    {
        // Only the dedicated server is capped: frames there do nothing but run ticks, and an
        // uncapped headless loop spins a core. Clients draw as fast as they can.
        Engine.MaxFps = SimulationRate.TicksPerSecond;
        _serverEnet = EnetTransport.Listen(config.Address, config.Port);
        AddServer(new CountingTransport(LinkSimulation.Wrap(_serverEnet, config.SimulatedNetwork)), world, maps);
        GD.Print(
            "server listening on ", config.Address, " port ", config.Port, ", map ", config.Map,
            ", protocol ", ProtocolVersion.Current, ", config ", configPath);
    }

    /// <summary>
    /// Development only: a server in this process on the client's port, on the address and playing the map in
    /// <c>dev.cfg</c>, unless one already listens there.
    /// </summary>
    private void StartLocalServer(string address, int port, GodotPhysicsWorld world, MapHost maps)
    {
        if (!EnetTransport.TryListen(address, port, out var transport) || transport == null)
        {
            GD.Print("a server already listens on port ", port, ", joining it");
            return;
        }

        _serverEnet = transport;
        AddServer(new CountingTransport(transport), world, maps);
        GD.Print("local server listening on ", address, " port ", port, ", map ", maps.CurrentName);
    }

    private void AddServer(CountingTransport transport, GodotPhysicsWorld world, MapHost maps)
    {
        var map = maps.Current!;
        var session = new ServerSession(
            transport, new GodotTimeSource(), world, maps.CurrentName!, NewMatchSeed(), MapSpawns.Read(map),
            MapPickups.Read(map));
        var host = new ServerHost(session);
        AddChild(host);
        if (OS.IsDebugBuild())
        {
            AddChild(new ServerMonitors(host, transport));
        }
    }
}
