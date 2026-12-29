using Game.Debug;
using Game.Maps;
using Game.Net.LinkSim;
using Game.Net.Players;
using Game.Net.Transport;
using Game.Physics;
using Game.Settings;
using Game.Simulation;
using Game.UI;

using System;
using System.Globalization;

using Godot;

namespace Game.Client;

/// <summary>
/// The client between matches: the connect screen, one connection at a time, and back to the screen
/// with the reason when it ends.
/// </summary>
public partial class ClientRoot : Node
{
    /// <summary>Over the match's layers, under <see cref="ErrorDialog"/>.</summary>
    private const int ScreenLayer = 64;

    private readonly GodotPhysicsWorld _world;
    private readonly MapHost _maps;
    private readonly GameSettings _settings;
    private readonly LaunchOptions _options;
    private readonly ConnectScreen _screen;
    private Node? _connection;
    private ClientHost? _host;
    private ClientState _shownState;
    private EnetTransport? _enet;

    public ClientRoot(GodotPhysicsWorld world, MapHost maps, GameSettings settings, LaunchOptions options)
    {
        _world = world;
        _maps = maps;
        _settings = settings;
        _options = options;
        _screen = new ConnectScreen(settings, () => Connect(_settings.Address, _settings.Port));
    }

    public override void _Ready()
    {
        _settings.Apply(GetTree().Root);
        // Above the match's own layers, its warm-up cover among them, which is black from the moment it connects.
        var ui = new CanvasLayer { Layer = ScreenLayer };
        AddChild(ui);
        ui.AddChild(_screen);
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (_options.ConnectsAtOnce)
        {
            Connect(_options.Host, _options.Port);
        }
    }

    public override void _ExitTree()
    {
        _enet?.Dispose();
    }

    private void Connect(string host, int port)
    {
        End(null);
        try
        {
            _enet = EnetTransport.Connect(host, port);
        }
        catch (Exception exception)
        {
            GD.PrintErr("cannot connect to ", host, ":", port, ": ", exception);
            _screen.ShowMessage(Texts.CouldNotConnectBecause(exception.Message));
            return;
        }

        var transport = new CountingTransport(LinkSimulation.Wrap(_enet, _options.SimulatedNetwork));
        var name = _options.RandomizesName ? RandomDebugName() : _options.PlayerName ?? _settings.Name;
        var session = new ClientSession(
            transport, new GodotTimeSource(), _world, name, _options.Body ?? _settings.Body);
        _connection = new Node { Name = "Connection" };
        AddChild(_connection);
        var clientHost = new ClientHost(
            session, _world, _maps, _settings, reason => CallDeferred(MethodName.End, reason));
        _connection.AddChild(clientHost);
        _host = clientHost;
        _shownState = ClientState.Connecting;
        if (OS.IsDebugBuild())
        {
            _connection.AddChild(new ClientMonitors(session, transport));
            _connection.AddChild(new DebugOverlay(session, _options.ShowsDebugOverlay));
            _connection.AddChild(new HitboxView(session));
        }

        _screen.ShowStatus(Texts.ConnectingTo(host, port), 0.0);
        GD.Print("client connecting to ", host, ":", port, " as ", name);
    }

    /// <summary>The connect screen tells how the connection goes; the match shows once playing.</summary>
    public override void _Process(double delta)
    {

        if (_host == null)
        {
            return;
        }

        if (_host.State == ClientState.Connecting)
        {
            ShowConnecting();
            return;
        }

        if (_host.State == _shownState)
        {
            return;
        }

        _shownState = _host.State;
        if (_shownState == ClientState.Loading)
        {
            _screen.ShowStatus(Texts.LoadingMap);
        }
        else if (_shownState == ClientState.Playing)
        {
            _screen.Visible = false;
            Input.MouseMode = Input.MouseModeEnum.Captured;
        }
    }

    /// <summary>The bar fills toward the connect timeout.</summary>
    private void ShowConnecting()
    {
        var left = _host?.ConnectSecondsLeft ?? ClientSession.ConnectTimeoutSeconds;
        _screen.ShowProgress(1.0 - left / ClientSession.ConnectTimeoutSeconds);
    }

    /// <summary>Development runs only: not a shown text, so not translated.</summary>
    private static string RandomDebugName() =>
        PlayerName.Fallback + Random.Shared.Next(1000, 10000).ToString(CultureInfo.InvariantCulture);

    /// <summary>Drops the connection; with a reason, shows the connect screen again.</summary>
    private void End(string? reason)
    {
        if (_connection != null)
        {
            // Out of the tree first: nothing may poll the transport once it is disposed.
            RemoveChild(_connection);
            _connection.QueueFree();
            _connection = null;
            _host = null;
        }

        _enet?.Dispose();
        _enet = null;
        if (reason != null)
        {
            _screen.ShowMessage(reason);
        }
    }
}
