using Game.Audio;
using Game.Net.Messages;
using Game.Net.Transport;
using Game.Players;
using Game.Simulation;

using System.Collections.Generic;

using Godot;

namespace Game.Settings;

/// <summary>What the player chose, kept in <c>user://settings.cfg</c> between runs.</summary>
public sealed class GameSettings
{
    public const float MinSensitivity = 0.0005f;
    public const float MaxSensitivity = 0.01f;
    public const float MinFov = 70f;
    public const float MaxFov = 120f;

    private const string Path = "user://settings.cfg";
    private const string Connection = "connection";
    private const string View = "view";
    private const string Sound = "audio";
    private const string MasterBus = "Master";

    private readonly List<Vector2I> _choices = new();

    public string Address { get; set; } = LaunchOptions.DefaultHost;

    public int Port { get; set; } = NetworkPort.Default;

    public string Name { get; set; } = PlayerName.Fallback;

    /// <summary>The character played as; sent on joining, so a change shows from the next match.</summary>
    public BodyId Body { get; set; } = BodyId.Male;

    /// <summary>Radians of turn per pixel of mouse motion.</summary>
    public float Sensitivity { get; set; } = 0.003f;

    /// <summary>Vertical field of view in degrees.</summary>
    public float Fov { get; set; } = 90f;

    public DisplayMode Mode { get; set; } = DisplayMode.Windowed;

    /// <summary>Chosen resolution, see <see cref="Resolutions"/>; zero for the largest the screen allows.</summary>
    public Vector2I Resolution { get; set; }

    /// <summary>Loudness from 0 (silent) to 1 (as mixed).</summary>
    public float MasterVolume { get; set; } = 1f;

    public float EffectsVolume { get; set; } = 1f;

    public float InterfaceVolume { get; set; } = 1f;

    public bool ShowFps { get; set; }

    public bool ShowPing { get; set; }

    /// <summary>The own arms holding the weapon in first person; off, the weapon floats alone.</summary>
    public bool ShowHands { get; set; } = true;

    /// <summary>The own body below the view, torso and legs; its shadow shows either way.</summary>
    public bool ShowLegs { get; set; } = true;

    public GraphicsSettings Graphics { get; } = new();

    public static GameSettings Load()
    {
        var settings = new GameSettings();
        var config = new ConfigFile();
        if (config.Load(Path) != Error.Ok)
        {
            return settings;
        }

        settings.Address = config.GetValue(Connection, "address", settings.Address).AsString();
        settings.Port = config.GetValue(Connection, "port", settings.Port).AsInt32();
        settings.Name = PlayerName.Sanitize(config.GetValue(Connection, "name", settings.Name).AsString());
        settings.Body = LoadBody(config, settings.Body);
        settings.Sensitivity = Mathf.Clamp(
            config.GetValue(View, "sensitivity", settings.Sensitivity).AsSingle(), MinSensitivity, MaxSensitivity);
        settings.Fov = Mathf.Clamp(config.GetValue(View, "fov", settings.Fov).AsSingle(), MinFov, MaxFov);
        settings.Mode = LoadMode(config, settings.Mode);
        settings.Resolution = new Vector2I(
            config.GetValue(View, "resolution_width", 0).AsInt32(),
            config.GetValue(View, "resolution_height", 0).AsInt32());
        settings.MasterVolume = LoadVolume(config, "master", settings.MasterVolume);
        settings.EffectsVolume = LoadVolume(config, "effects", settings.EffectsVolume);
        settings.InterfaceVolume = LoadVolume(config, "interface", settings.InterfaceVolume);
        settings.ShowFps = config.GetValue(View, "show_fps", settings.ShowFps).AsBool();
        settings.ShowPing = config.GetValue(View, "show_ping", settings.ShowPing).AsBool();
        settings.ShowHands = config.GetValue(View, "show_hands", settings.ShowHands).AsBool();
        settings.ShowLegs = config.GetValue(View, "show_legs", settings.ShowLegs).AsBool();
        settings.Graphics.Load(config);
        return settings;
    }

    public void Save()
    {
        var config = new ConfigFile();
        config.SetValue(Connection, "address", Address);
        config.SetValue(Connection, "port", Port);
        config.SetValue(Connection, "name", Name);
        config.SetValue(Connection, "body", (int)Body);
        config.SetValue(View, "sensitivity", Sensitivity);
        config.SetValue(View, "fov", Fov);
        config.SetValue(View, "display_mode", (int)Mode);
        config.SetValue(View, "resolution_width", Resolution.X);
        config.SetValue(View, "resolution_height", Resolution.Y);
        config.SetValue(Sound, "master", MasterVolume);
        config.SetValue(Sound, "effects", EffectsVolume);
        config.SetValue(Sound, "interface", InterfaceVolume);
        config.SetValue(View, "show_fps", ShowFps);
        config.SetValue(View, "show_ping", ShowPing);
        config.SetValue(View, "show_hands", ShowHands);
        config.SetValue(View, "show_legs", ShowLegs);
        Graphics.Save(config);
        config.Save(Path);
    }

    /// <summary>Applies every setting: window, volumes, graphics on the nodes under <paramref name="root"/>.</summary>
    public void Apply(Window root)
    {
        ApplyDisplay(root);
        ApplyVolumes();
        ApplyGraphics(root);
    }

    /// <summary>Graphics on the nodes under <paramref name="root"/>, world at the chosen resolution.</summary>
    public void ApplyGraphics(Window root)
    {
        var resolution = ResolutionChoices(root, _choices);
        var scale = Mode == DisplayMode.Windowed
            ? Graphics.RenderScale
            : Resolutions.Scale3D(resolution, DisplayServer.ScreenGetSize(root.CurrentScreen), Graphics.RenderScale);
        Graphics.Apply(root, scale);
    }

    /// <summary>
    /// Fills <paramref name="into"/> with the resolutions the <paramref name="root"/> window's screen offers in
    /// <see cref="Mode"/>, and returns the one in use: the chosen one, or the nearest offered.
    /// </summary>
    public Vector2I ResolutionChoices(Window root, List<Vector2I> into)
    {
        var screen = root.CurrentScreen;
        Resolutions.Choices(
            Mode, DisplayServer.ScreenGetSize(screen), DisplayServer.ScreenGetUsableRect(screen).Size, into);
        return Resolutions.Nearest(Resolution, into);
    }

    /// <summary>Changes the window only where it differs, so other settings changes never make it flicker.</summary>
    private void ApplyDisplay(Window root)
    {
        var mode = Mode switch
        {
            DisplayMode.Borderless => Window.ModeEnum.Fullscreen,
            DisplayMode.Fullscreen => Window.ModeEnum.ExclusiveFullscreen,
            _ => Window.ModeEnum.Windowed,
        };
        if (root.Mode != mode)
        {
            root.Mode = mode;
        }

        if (Mode != DisplayMode.Windowed)
        {
            return;
        }

        root.Unresizable = true;
        var size = ResolutionChoices(root, _choices);
        if (root.Size != size)
        {
            root.Size = size;
            root.MoveToCenter();
        }
    }

    private void ApplyVolumes()
    {
        ApplyVolume(MasterBus, MasterVolume);
        ApplyVolume(SoundPaths.SfxBus, EffectsVolume);
        ApplyVolume(SoundPaths.UiBus, InterfaceVolume);
    }

    /// <summary>The display mode; settings saved before it existed had only a fullscreen switch.</summary>
    private static DisplayMode LoadMode(ConfigFile config, DisplayMode fallback)
    {
        if (!config.HasSectionKey(View, "display_mode"))
        {
            return config.GetValue(View, "fullscreen", false).AsBool() ? DisplayMode.Borderless : fallback;
        }

        var value = config.GetValue(View, "display_mode", (int)fallback).AsInt32();
        return value >= 0 && value <= (int)DisplayMode.Fullscreen ? (DisplayMode)value : fallback;
    }

    private static BodyId LoadBody(ConfigFile config, BodyId fallback)
    {
        var value = config.GetValue(Connection, "body", (int)fallback).AsInt32();
        return value >= 0 && value <= (int)HelloMessage.LastBody ? (BodyId)value : fallback;
    }

    private static float LoadVolume(ConfigFile config, string key, float fallback)
    {
        return Mathf.Clamp(config.GetValue(Sound, key, fallback).AsSingle(), 0f, 1f);
    }

    private static void ApplyVolume(string bus, float volume)
    {
        var index = AudioServer.GetBusIndex(bus);
        if (index < 0)
        {
            return;
        }

        AudioServer.SetBusMute(index, volume <= 0f);
        AudioServer.SetBusVolumeLinear(index, volume);
    }
}
