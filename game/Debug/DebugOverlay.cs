using Game.Client;
using Game.Simulation;
using Game.Simulation.Packing;

using System;
using System.Globalization;
using System.Text;

using Godot;

namespace Game.Debug;

/// <summary>
/// Debug builds only. F3 shows Godot's frame monitors and the custom monitors as text; F4 cycles the viewport's debug
/// draw (wireframe, overdraw, unshaded); F5 is <see cref="HitboxView"/>'s. Only reads; the text is rebuilt a few times
/// a second while shown.
/// </summary>
public partial class DebugOverlay : CanvasLayer
{
    private const double RefreshSeconds = 0.25;
    private const int FontSize = 14;
    private const string RowFormat = "{0,-30}{1,10:0.0}\n";
    private const string TextRowFormat = "{0,-30}{1}\n";

    private static readonly string[] Rows =
    {
        MonitorIds.Ping, MonitorIds.Jitter, MonitorIds.SnapshotLoss, MonitorIds.InKilobytes,
        MonitorIds.OutKilobytes, MonitorIds.InputSlack, MonitorIds.TimeScale, MonitorIds.Corrections,
        MonitorIds.LastCorrection, MonitorIds.InterpolationDelay, MonitorIds.Speed, MonitorIds.OnGround,
        MonitorIds.GcGen0, MonitorIds.GcGen1, MonitorIds.GcGen2, MonitorIds.AllocatedPerFrame,
        MonitorIds.ServerTick, MonitorIds.ServerWorstFrame, MonitorIds.ServerTicksPerSecond,
        MonitorIds.ServerPlayers, MonitorIds.ServerInKilobytes, MonitorIds.ServerOutKilobytes,
    };

    private static readonly Viewport.DebugDrawEnum[] DrawModes =
    {
        Viewport.DebugDrawEnum.Disabled,
        Viewport.DebugDrawEnum.Wireframe,
        Viewport.DebugDrawEnum.Overdraw,
        Viewport.DebugDrawEnum.Unshaded,
    };

    private readonly ClientSession _session;
    private readonly bool _startsVisible;
    private readonly StringName[] _rowIds = new StringName[Rows.Length];
    private readonly StringBuilder _text = new();
    private readonly Label _label = new();
    private readonly PanelContainer _panel = new();
    private double _secondsSinceRefresh = RefreshSeconds;
    private double _worstFrameSeconds;
    private double _shownWorstFrameSeconds;
    private double _secondsSinceWorstReset;
    private int _drawMode;

    public DebugOverlay(ClientSession session, bool startsVisible)
    {
        _session = session;
        _startsVisible = startsVisible;
        for (var i = 0; i < Rows.Length; i++)
        {
            _rowIds[i] = new StringName(Rows[i]);
        }
    }

    public override void _Ready()
    {
        Layer = 100;
        var font = new SystemFont { FontNames = new[] { "Menlo", "Consolas", "monospace" } };
        _label.AddThemeFontOverride("font", font);
        _label.AddThemeFontSizeOverride("font_size", FontSize);
        _panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0f, 0f, 0f, 0.6f),
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        });
        _panel.Position = new Vector2(8, 8);
        _panel.MouseFilter = Control.MouseFilterEnum.Ignore;
        _panel.AddChild(_label);
        _panel.Visible = _startsVisible;
        AddChild(_panel);
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (inputEvent is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (key.PhysicalKeycode == Key.F3)
        {
            _panel.Visible = !_panel.Visible;
            _secondsSinceRefresh = RefreshSeconds;
        }
        else if (key.PhysicalKeycode == Key.F4)
        {
            _drawMode = (_drawMode + 1) % DrawModes.Length;
            GetViewport().DebugDraw = DrawModes[_drawMode];
        }
    }

    public override void _Process(double delta)
    {
        TrackWorstFrame(delta);
        _secondsSinceRefresh += delta;
        if (!_panel.Visible || _secondsSinceRefresh < RefreshSeconds)
        {
            return;
        }

        _secondsSinceRefresh = 0;
        _label.Text = BuildText();
    }

    private void TrackWorstFrame(double delta)
    {
        _worstFrameSeconds = Math.Max(_worstFrameSeconds, delta);
        _secondsSinceWorstReset += delta;
        if (_secondsSinceWorstReset < 1.0)
        {
            return;
        }

        _shownWorstFrameSeconds = _worstFrameSeconds;
        _worstFrameSeconds = 0;
        _secondsSinceWorstReset = 0;
    }

    private string BuildText()
    {
        var fps = Performance.GetMonitor(Performance.Monitor.TimeFps);
        _text.Clear();
        AppendRow("Frame/FPS", fps);
        AppendRow("Frame/Frame ms", fps > 0 ? 1000.0 / fps : 0);
        AppendRow("Frame/Worst frame ms", _shownWorstFrameSeconds * 1000.0);
        AppendRow("Frame/Draw calls", Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame));
        AppendRow("Frame/Draw mode", _drawMode);
        for (var i = 0; i < _rowIds.Length; i++)
        {
            if (Performance.HasCustomMonitor(_rowIds[i]))
            {
                AppendRow(Rows[i], Performance.GetCustomMonitor(_rowIds[i]).AsDouble());
            }
        }

        AppendPlayer();
        return _text.ToString();
    }

    /// <summary>Position and angles can be negative, which monitors cannot show; read from the session.</summary>
    private void AppendPlayer()
    {
        var own = _session.PredictedState;
        AppendRow("Player/X", own.Position.X);
        AppendRow("Player/Y", own.Position.Y);
        AppendRow("Player/Z", own.Position.Z);
        AppendRow("Player/Yaw deg", YawAngle.ToRadians(own.Yaw) * 180.0 / Math.PI);
        AppendRow("Player/Client tick", _session.CurrentTick);
        AppendRow("Player/Server tick", Math.Max(_session.NewestServerTick, 0));
        AppendText("Player/Death sound", _session.DeathVoiceOf(_session.OwnEntityId).ToString());
    }

    private void AppendText(string label, string value)
    {
        _text.AppendFormat(CultureInfo.InvariantCulture, TextRowFormat, label, value);
    }

    private void AppendRow(string label, double value)
    {
        _text.AppendFormat(CultureInfo.InvariantCulture, RowFormat, label, value);
    }
}
