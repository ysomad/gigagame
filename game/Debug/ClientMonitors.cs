using Game.Client;
using Game.Movement;
using Game.Net.Transport;
using Game.Simulation;

using System;

using Godot;

namespace Game.Debug;

/// <summary>Publishes the client's network, netcode, player and memory numbers as custom monitors.</summary>
public partial class ClientMonitors : Node
{
    private const double BytesPerKilobyte = 1024;

    private readonly ClientSession _session;
    private readonly CountingTransport _transport;
    private readonly MonitorRegistry _monitors = new();
    private readonly RateMeter _bytesIn = new();
    private readonly RateMeter _bytesOut = new();
    private readonly RateMeter _allocated = new();
    private readonly RateMeter _frames = new();
    private long _frameCount;

    public ClientMonitors(ClientSession session, CountingTransport transport)
    {
        _session = session;
        _transport = transport;
    }

    public override void _Ready()
    {
        var stats = _session.Stats;
        _monitors.Add(MonitorIds.Ping, () => stats.PingMilliseconds);
        _monitors.Add(MonitorIds.Jitter, () => stats.JitterMilliseconds);
        _monitors.Add(MonitorIds.SnapshotLoss, () => stats.SnapshotLossPercent);
        _monitors.Add(MonitorIds.InKilobytes, () => _bytesIn.PerSecond / BytesPerKilobyte);
        _monitors.Add(MonitorIds.OutKilobytes, () => _bytesOut.PerSecond / BytesPerKilobyte);
        _monitors.Add(MonitorIds.InputSlack, () => Math.Max(_session.LastInputSlack, 0));
        _monitors.Add(MonitorIds.TimeScale, () => _session.ClockTimeScale);
        _monitors.Add(MonitorIds.Corrections, () => stats.CorrectionsPerSecond);
        _monitors.Add(MonitorIds.LastCorrection, () => stats.LastCorrectionCentimeters);
        _monitors.Add(
            MonitorIds.InterpolationDelay, () => _session.InterpolationDelayTicks * SimulationRate.MillisecondsPerTick);
        _monitors.Add(MonitorIds.Speed, HorizontalSpeedUnits);
        _monitors.Add(MonitorIds.OnGround, () => _session.IsOwnPlayerOnGround() ? 1 : 0);
        _monitors.Add(MonitorIds.GcGen0, () => GC.CollectionCount(0));
        _monitors.Add(MonitorIds.GcGen1, () => GC.CollectionCount(1));
        _monitors.Add(MonitorIds.GcGen2, () => GC.CollectionCount(2));
        _monitors.Add(MonitorIds.AllocatedPerFrame, AllocatedPerFrame);
    }

    public override void _Process(double delta)
    {
        _bytesIn.Update(_transport.BytesReceived, delta);
        _bytesOut.Update(_transport.BytesSent, delta);
        _allocated.Update(GC.GetAllocatedBytesForCurrentThread(), delta);
        _frames.Update(++_frameCount, delta);
    }

    public override void _ExitTree()
    {
        _monitors.RemoveAll();
    }

    private double HorizontalSpeedUnits()
    {
        return PlayerMovement.HorizontalSpeed(_session.PredictedState.Velocity) * MovementSettings.UnitsPerMeter;
    }

    /// <summary>Main thread only, averaged over the last second; includes the overlay's text while shown.</summary>
    private double AllocatedPerFrame() => _frames.PerSecond > 0 ? _allocated.PerSecond / _frames.PerSecond : 0;
}
