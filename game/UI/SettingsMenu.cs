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
    private readonly GameSettings _settings;
    private readonly Action _disconnect;
    private readonly List<Vector2I> _resolutions = new();
    private OptionButton? _resolution;
    private HSlider? _renderScale;
    private OptionButton? _msaa;
    private OptionButton? _screenSpaceAA;
    private OptionButton? _shadows;
    private OptionButton? _ambientOcclusion;
    private CheckBox? _indirectLight;
    private CheckBox? _glow;

    public SettingsMenu(GameSettings settings, Action disconnect)
    {
        _settings = settings;
        _disconnect = disconnect;
    }

    /// <summary>Raised after any setting changes; the settings are saved already.</summary>
    public event Action? Changed;

    private bool IsOpen => Visible;

    private GraphicsSettings Graphics => _settings.Graphics;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
        var box = Ui.CenteredPanel(this, Ui.WidePanelWidth);
        box.AddChild(Ui.Label(Texts.Settings, 26));
        var tabs = new TabContainer { UseHiddenTabsForMinSize = true };
        box.AddChild(tabs);
        AddGameTab(Tab(tabs, Texts.GameTab));
        AddGraphicsTab(Tab(tabs, Texts.GraphicsTab));
        AddAudioTab(Tab(tabs, Texts.AudioTab));
        var buttons = Ui.ButtonRow(box);
        Ui.Button(buttons, Texts.Resume).Pressed += Close;
        Ui.Button(buttons, Texts.Disconnect).Pressed += () =>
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

    private static GridContainer Tab(TabContainer tabs, string title)
    {
        var page = Ui.Rows();
        tabs.AddChild(page);
        tabs.SetTabTitle(tabs.GetTabCount() - 1, title);
        return page;
    }

    private void AddGameTab(GridContainer page)
    {
        var sensitivity = Ui.Slider(
            page, Texts.Sensitivity, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, 0.0001,
            _settings.Sensitivity);
        sensitivity.ValueChanged += value => Apply(() => _settings.Sensitivity = (float)value);
        var fov = Ui.Slider(page, Texts.FieldOfView, GameSettings.MinFov, GameSettings.MaxFov, 1, _settings.Fov);
        fov.ValueChanged += value => Apply(() => _settings.Fov = (float)value);
        var viewmodelFov = Ui.Slider(
            page, Texts.ViewmodelFov, GraphicsSettings.MinViewmodelFov, GraphicsSettings.MaxViewmodelFov, 1,
            Graphics.ViewmodelFov);
        viewmodelFov.ValueChanged += value => Apply(() => Graphics.ViewmodelFov = (float)value);
        var mode = Ui.Choice(page, Texts.DisplayMode, Texts.DisplayModes, (int)_settings.Mode);
        mode.ItemSelected += index =>
        {
            Apply(() => _settings.Mode = (DisplayMode)index);
            ShowResolutions();
        };
        _resolution = Ui.Choice(page, Texts.Resolution, Array.Empty<string>(), -1);
        _resolution.ItemSelected += index => Apply(() => _settings.Resolution = _resolutions[(int)index]);
        ShowResolutions();
        Ui.Check(page, Texts.ShowFps, _settings.ShowFps).Toggled += on => Apply(() => _settings.ShowFps = on);
        Ui.Check(page, Texts.ShowPing, _settings.ShowPing).Toggled += on => Apply(() => _settings.ShowPing = on);
    }

    private void AddGraphicsTab(GridContainer page)
    {
        var preset = Ui.Choice(page, Texts.Preset, Texts.Presets, -1);
        preset.ItemSelected += index =>
        {
            Apply(() => Graphics.UsePreset((GraphicsPreset)index));
            ShowGraphics();
        };
        _renderScale = Ui.Slider(
            page, Texts.RenderScale, GraphicsSettings.MinRenderScale, GraphicsSettings.MaxRenderScale, 0.05, 1);
        _renderScale.ValueChanged += value => Apply(() => Graphics.RenderScale = (float)value);
        _msaa = Ui.Choice(page, Texts.Msaa, Texts.MsaaLevels, 0);
        _msaa.ItemSelected += index => Apply(() => Graphics.Msaa = (Viewport.Msaa)index);
        _screenSpaceAA = Ui.Choice(page, Texts.ScreenSpaceAA, Texts.ScreenSpaceAAModes, 0);
        _screenSpaceAA.ItemSelected += index => Apply(() => Graphics.ScreenSpaceAA = (Viewport.ScreenSpaceAAEnum)index);
        _shadows = Ui.Choice(page, Texts.Shadows, Texts.Qualities, 0);
        _shadows.ItemSelected += index => Apply(() => Graphics.Shadows = (Quality)index);
        _ambientOcclusion = Ui.Choice(page, Texts.AmbientOcclusion, Texts.Qualities, 0);
        _ambientOcclusion.ItemSelected += index => Apply(() => Graphics.AmbientOcclusion = (Quality)index);
        _indirectLight = Ui.Check(page, Texts.IndirectLight, false);
        _indirectLight.Toggled += on => Apply(() => Graphics.IndirectLight = on);
        _glow = Ui.Check(page, Texts.Glow, false);
        _glow.Toggled += on => Apply(() => Graphics.Glow = on);
        var brightness = Ui.Slider(
            page, Texts.Brightness, GraphicsSettings.MinBrightness, GraphicsSettings.MaxBrightness, 0.05,
            Graphics.Brightness);
        brightness.ValueChanged += value => Apply(() => Graphics.Brightness = (float)value);
        ShowGraphics();
    }

    private void AddAudioTab(GridContainer page)
    {
        var master = Ui.Slider(page, Texts.MasterVolume, 0, 1, 0.01, _settings.MasterVolume);
        master.ValueChanged += value => Apply(() => _settings.MasterVolume = (float)value);
        var effects = Ui.Slider(page, Texts.EffectsVolume, 0, 1, 0.01, _settings.EffectsVolume);
        effects.ValueChanged += value => Apply(() => _settings.EffectsVolume = (float)value);
        var ui = Ui.Slider(page, Texts.InterfaceVolume, 0, 1, 0.01, _settings.InterfaceVolume);
        ui.ValueChanged += value => Apply(() => _settings.InterfaceVolume = (float)value);
    }

    /// <summary>Lists the resolutions the screen offers in the current display mode, the one in use chosen.</summary>
    private void ShowResolutions()
    {
        var current = _settings.ResolutionChoices(GetTree().Root, _resolutions);
        _resolution!.Clear();
        foreach (var size in _resolutions)
        {
            _resolution.AddItem(Texts.Size(size.X, size.Y));
        }

        _resolution.Select(_resolutions.IndexOf(current));
    }

    /// <summary>Puts the graphics controls on the current values, as a preset left them, without applying.</summary>
    private void ShowGraphics()
    {
        _renderScale!.SetValueNoSignal(Graphics.RenderScale);
        _msaa!.Select((int)Graphics.Msaa);
        _screenSpaceAA!.Select((int)Graphics.ScreenSpaceAA);
        _shadows!.Select((int)Graphics.Shadows);
        _ambientOcclusion!.Select((int)Graphics.AmbientOcclusion);
        _indirectLight!.SetPressedNoSignal(Graphics.IndirectLight);
        _glow!.SetPressedNoSignal(Graphics.Glow);
    }

    private void Apply(Action change)
    {
        change();
        _settings.Apply(GetTree().Root);
        _settings.Save();
        Changed?.Invoke();
    }
}
