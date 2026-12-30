using Game.Settings;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.UI;

/// <summary>
/// Esc during a match, in three tabs: game (sensitivity, field of view, display mode and
/// resolution, counters), graphics
/// (a preset or each choice) and audio (volumes); then resume or disconnect.
/// </summary>
public partial class SettingsMenu : Control
{
    private const string ScenePath = "res://UI/SettingsMenu/SettingsMenu.tscn";

    private readonly List<Vector2I> _resolutions = new();
    private GameSettings _settings = null!;
    private Action _disconnect = null!;
    private OptionButton _resolution = null!;
    private HSlider _renderScale = null!;
    private OptionButton _msaa = null!;
    private OptionButton _screenSpaceAA = null!;
    private OptionButton _shadows = null!;
    private OptionButton _ambientOcclusion = null!;
    private CheckBox _indirectLight = null!;
    private CheckBox _glow = null!;

    public static SettingsMenu Create(GameSettings settings, Action disconnect)
    {
        var menu = GD.Load<PackedScene>(ScenePath).Instantiate<SettingsMenu>();
        menu._settings = settings;
        menu._disconnect = disconnect;
        return menu;
    }

    /// <summary>Raised after any setting changes; the settings are saved already.</summary>
    public event Action? Changed;

    private bool IsOpen => Visible;

    private GraphicsSettings Graphics => _settings.Graphics;

    public override void _Ready()
    {
        BindGame();
        BindGraphics();
        BindAudio();
        GetNode<Button>("%Resume").Pressed += Close;
        GetNode<Button>("%Disconnect").Pressed += () =>
        {
            Close();
            _disconnect();
        };
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (inputEvent is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }

            GetViewport().SetInputAsHandled();
        }
    }

    private void Open()
    {
        Visible = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    private void Close()
    {
        Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    private void BindGame()
    {
        Slider("%Sensitivity", GameSettings.MinSensitivity, GameSettings.MaxSensitivity, _settings.Sensitivity)
            .ValueChanged += value => Apply(() => _settings.Sensitivity = (float)value);
        Slider("%Fov", GameSettings.MinFov, GameSettings.MaxFov, _settings.Fov)
            .ValueChanged += value => Apply(() => _settings.Fov = (float)value);
        var viewmodelFov = Graphics.ViewmodelFov;
        Slider("%ViewmodelFov", GraphicsSettings.MinViewmodelFov, GraphicsSettings.MaxViewmodelFov, viewmodelFov)
            .ValueChanged += value => Apply(() => Graphics.ViewmodelFov = (float)value);
        Choice("%DisplayMode", Texts.DisplayModes, (int)_settings.Mode).ItemSelected += index =>
        {
            Apply(() => _settings.Mode = (DisplayMode)index);
            ShowResolutions();
        };
        _resolution = GetNode<OptionButton>("%Resolution");
        _resolution.ItemSelected += index => Apply(() => _settings.Resolution = _resolutions[(int)index]);
        ShowResolutions();
        Check("%ShowHands", _settings.ShowHands).Toggled += on => Apply(() => _settings.ShowHands = on);
        Check("%ShowLegs", _settings.ShowLegs).Toggled += on => Apply(() => _settings.ShowLegs = on);
        Check("%ShowFps", _settings.ShowFps).Toggled += on => Apply(() => _settings.ShowFps = on);
        Check("%ShowPing", _settings.ShowPing).Toggled += on => Apply(() => _settings.ShowPing = on);
    }

    private void BindGraphics()
    {
        Choice("%Preset", Texts.Presets, -1).ItemSelected += index =>
        {
            Apply(() => Graphics.UsePreset((GraphicsPreset)index));
            ShowGraphics();
        };
        _renderScale = Slider("%RenderScale", GraphicsSettings.MinRenderScale, GraphicsSettings.MaxRenderScale, 1);
        _renderScale.ValueChanged += value => Apply(() => Graphics.RenderScale = (float)value);
        _msaa = Choice("%Msaa", Texts.MsaaLevels, 0);
        _msaa.ItemSelected += index => Apply(() => Graphics.Msaa = (Viewport.Msaa)index);
        _screenSpaceAA = Choice("%ScreenSpaceAA", Texts.ScreenSpaceAAModes, 0);
        _screenSpaceAA.ItemSelected += index => Apply(() => Graphics.ScreenSpaceAA = (Viewport.ScreenSpaceAAEnum)index);
        _shadows = Choice("%Shadows", Texts.Qualities, 0);
        _shadows.ItemSelected += index => Apply(() => Graphics.Shadows = (Quality)index);
        _ambientOcclusion = Choice("%AmbientOcclusion", Texts.Qualities, 0);
        _ambientOcclusion.ItemSelected += index => Apply(() => Graphics.AmbientOcclusion = (Quality)index);
        _indirectLight = Check("%IndirectLight", false);
        _indirectLight.Toggled += on => Apply(() => Graphics.IndirectLight = on);
        _glow = Check("%Glow", false);
        _glow.Toggled += on => Apply(() => Graphics.Glow = on);
        Slider("%Brightness", GraphicsSettings.MinBrightness, GraphicsSettings.MaxBrightness, Graphics.Brightness)
            .ValueChanged += value => Apply(() => Graphics.Brightness = (float)value);
        ShowGraphics();
    }

    private void BindAudio()
    {
        Slider("%MasterVolume", 0, 1, _settings.MasterVolume)
            .ValueChanged += value => Apply(() => _settings.MasterVolume = (float)value);
        Slider("%EffectsVolume", 0, 1, _settings.EffectsVolume)
            .ValueChanged += value => Apply(() => _settings.EffectsVolume = (float)value);
        Slider("%InterfaceVolume", 0, 1, _settings.InterfaceVolume)
            .ValueChanged += value => Apply(() => _settings.InterfaceVolume = (float)value);
    }

    /// <summary>The scene's slider, its range from the settings' limits, on <paramref name="value"/>.</summary>
    private HSlider Slider(string path, double min, double max, double value)
    {
        var slider = GetNode<HSlider>(path);
        slider.MinValue = min;
        slider.MaxValue = max;
        slider.SetValueNoSignal(value);
        return slider;
    }

    /// <summary>The scene's dropdown, filled with <paramref name="items"/>, <paramref name="selected"/> on.</summary>
    private OptionButton Choice(string path, string[] items, int selected)
    {
        var choice = GetNode<OptionButton>(path);
        foreach (var item in items)
        {
            choice.AddItem(item);
        }

        choice.Select(selected);
        return choice;
    }

    private CheckBox Check(string path, bool on)
    {
        var check = GetNode<CheckBox>(path);
        check.SetPressedNoSignal(on);
        return check;
    }

    /// <summary>Lists the resolutions the screen offers in the current display mode, the one in use chosen.</summary>
    private void ShowResolutions()
    {
        var current = _settings.ResolutionChoices(GetTree().Root, _resolutions);
        _resolution.Clear();
        foreach (var size in _resolutions)
        {
            _resolution.AddItem(Texts.Size(size.X, size.Y));
        }

        _resolution.Select(_resolutions.IndexOf(current));
    }

    /// <summary>Puts the graphics controls on the current values, as a preset left them, without applying.</summary>
    private void ShowGraphics()
    {
        _renderScale.SetValueNoSignal(Graphics.RenderScale);
        _msaa.Select((int)Graphics.Msaa);
        _screenSpaceAA.Select((int)Graphics.ScreenSpaceAA);
        _shadows.Select((int)Graphics.Shadows);
        _ambientOcclusion.Select((int)Graphics.AmbientOcclusion);
        _indirectLight.SetPressedNoSignal(Graphics.IndirectLight);
        _glow.SetPressedNoSignal(Graphics.Glow);
    }

    private void Apply(Action change)
    {
        change();
        _settings.Apply(GetTree().Root);
        _settings.Save();
        Changed?.Invoke();
    }
}
