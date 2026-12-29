using Game.Net.Transport;
using Game.Server;

using Godot;

namespace Game.Debug;

/// <summary>Publishes the server's tick cost, players and traffic as custom monitors.</summary>
public partial class ServerMonitors : Node
{
    private const double BytesPerKilobyte = 1024;

    private readonly ServerHost _host;
    private readonly CountingTransport _transport;
    private readonly MonitorRegistry _monitors = new();
    private readonly RateMeter _bytesIn = new();
    private readonly RateMeter _bytesOut = new();

    public ServerMonitors(ServerHost host, CountingTransport transport)
    {
        _host = host;
        _transport = transport;
    }

    public override void _Ready()
    {
        _monitors.Add(MonitorIds.ServerTick, () => _host.AverageTickMicroseconds);
        _monitors.Add(MonitorIds.ServerWorstFrame, () => _host.WorstFrameMicroseconds);
        _monitors.Add(MonitorIds.ServerTicksPerSecond, () => _host.TicksPerSecond);
        _monitors.Add(MonitorIds.ServerPlayers, () => _host.PlayerCount);
        _monitors.Add(MonitorIds.ServerInKilobytes, () => _bytesIn.PerSecond / BytesPerKilobyte);
        _monitors.Add(MonitorIds.ServerOutKilobytes, () => _bytesOut.PerSecond / BytesPerKilobyte);
    }

    public override void _Process(double delta)
    {
        _bytesIn.Update(_transport.BytesReceived, delta);
        _bytesOut.Update(_transport.BytesSent, delta);
    }

    public override void _ExitTree()
    {
        _monitors.RemoveAll();
    }
}
