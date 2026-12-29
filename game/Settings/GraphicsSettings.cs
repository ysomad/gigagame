using Godot;

namespace Game.Settings;

/// <summary>
/// How the world is drawn: render scale, anti-aliasing, shadows, screen-space effects,
/// brightness and the weapon's field of view. Kept with the other settings in <see cref="GameSettings"/>.
/// The frame rate is never capped and VSync stays off (project settings), so neither is a choice here.
/// </summary>
public sealed class GraphicsSettings
{
    public const float MinRenderScale = 0.5f;
    public const float MaxRenderScale = 1f;
    public const float MinBrightness = 0.5f;
    public const float MaxBrightness = 1.5f;
    public const float MinViewmodelFov = 50f;
    public const float MaxViewmodelFov = 90f;

    private const string Section = "graphics";

    /// <summary>Fraction of the window's resolution the 3D world is drawn at, stretched up to it.</summary>
    public float RenderScale { get; set; } = 1f;

    public Viewport.Msaa Msaa { get; set; } = Viewport.Msaa.Msaa2X;

    public Viewport.ScreenSpaceAAEnum ScreenSpaceAA { get; set; } = Viewport.ScreenSpaceAAEnum.Disabled;

    public Quality Shadows { get; set; } = Quality.High;

    public Quality AmbientOcclusion { get; set; } = Quality.Medium;

    /// <summary>Screen-space indirect light: walls tint what is near them.</summary>
    public bool IndirectLight { get; set; }

    /// <summary>Bloom; the neon look depends on it.</summary>
    public bool Glow { get; set; } = true;

    public float Brightness { get; set; } = 1f;

    /// <summary>Vertical field of view the own weapon is drawn with, apart from the world's.</summary>
    public float ViewmodelFov { get; set; } = 70f;

    /// <summary>Sets everything a preset covers; brightness and the weapon's field of view stay.</summary>
    public void UsePreset(GraphicsPreset preset)
    {
        RenderScale = preset == GraphicsPreset.Low ? 0.75f : 1f;
        Msaa = preset switch
        {
            GraphicsPreset.Ultra => Viewport.Msaa.Msaa4X,
            GraphicsPreset.High => Viewport.Msaa.Msaa2X,
            _ => Viewport.Msaa.Disabled,
        };
        // On top of MSAA, SMAA smooths the same edges again: 0.65 ms at 1440p on an M1 Pro for nothing.
        ScreenSpaceAA = preset switch
        {
            GraphicsPreset.Low => Viewport.ScreenSpaceAAEnum.Fxaa,
            GraphicsPreset.Medium => Viewport.ScreenSpaceAAEnum.Smaa,
            _ => Viewport.ScreenSpaceAAEnum.Disabled,
        };
        Shadows = preset switch
        {
            GraphicsPreset.Low => Quality.Low,
            GraphicsPreset.Medium => Quality.Medium,
            _ => Quality.High,
        };
        AmbientOcclusion = preset switch
        {
            GraphicsPreset.Low => Quality.Off,
            GraphicsPreset.Medium => Quality.Low,
            GraphicsPreset.High => Quality.Medium,
            _ => Quality.High,
        };
        IndirectLight = preset == GraphicsPreset.Ultra;
        Glow = true;
    }

    public void Load(ConfigFile config)
    {
        RenderScale = Mathf.Clamp(Get(config, "render_scale", RenderScale).AsSingle(), MinRenderScale, MaxRenderScale);
        Msaa = (Viewport.Msaa)Mathf.Clamp(Get(config, "msaa", (int)Msaa).AsInt32(), 0, (int)Viewport.Msaa.Msaa8X);
        ScreenSpaceAA = (Viewport.ScreenSpaceAAEnum)Mathf.Clamp(
            Get(config, "screen_space_aa", (int)ScreenSpaceAA).AsInt32(), 0, (int)Viewport.ScreenSpaceAAEnum.Smaa);
        Shadows = LoadQuality(config, "shadows", Shadows);
        AmbientOcclusion = LoadQuality(config, "ambient_occlusion", AmbientOcclusion);
        IndirectLight = Get(config, "indirect_light", IndirectLight).AsBool();
        Glow = Get(config, "glow", Glow).AsBool();
        Brightness = Mathf.Clamp(Get(config, "brightness", Brightness).AsSingle(), MinBrightness, MaxBrightness);
        ViewmodelFov = Mathf.Clamp(
            Get(config, "viewmodel_fov", ViewmodelFov).AsSingle(), MinViewmodelFov, MaxViewmodelFov);
    }

    public void Save(ConfigFile config)
    {
        config.SetValue(Section, "render_scale", RenderScale);
        config.SetValue(Section, "msaa", (int)Msaa);
        config.SetValue(Section, "screen_space_aa", (int)ScreenSpaceAA);
        config.SetValue(Section, "shadows", (int)Shadows);
        config.SetValue(Section, "ambient_occlusion", (int)AmbientOcclusion);
        config.SetValue(Section, "indirect_light", IndirectLight);
        config.SetValue(Section, "glow", Glow);
        config.SetValue(Section, "brightness", Brightness);
        config.SetValue(Section, "viewmodel_fov", ViewmodelFov);
    }

    /// <summary>
    /// Applies to the window's 3D drawing, every sun and every world environment under
    /// <paramref name="root"/>, and the shadow and ambient occlusion quality, which are global. The world is drawn
    /// at <paramref name="scale3D"/> of the window: <see cref="RenderScale"/>, and the resolution's share of it.
    /// </summary>
    public void Apply(Window root, float scale3D)
    {
        ApplyTo(root, scale3D);
        var softShadows = Shadows switch
        {
            Quality.High => RenderingServer.ShadowQuality.SoftMedium,
            Quality.Medium => RenderingServer.ShadowQuality.SoftLow,
            _ => RenderingServer.ShadowQuality.Hard,
        };
        RenderingServer.DirectionalShadowAtlasSetSize(Shadows == Quality.Low ? 2048 : 4096, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(softShadows);
        foreach (var node in root.FindChildren("*", nameof(DirectionalLight3D), true, false))
        {
            ((DirectionalLight3D)node).ShadowEnabled = Shadows != Quality.Off;
        }

        var occlusion = AmbientOcclusion switch
        {
            Quality.High => RenderingServer.EnvironmentSsaoQuality.High,
            Quality.Medium => RenderingServer.EnvironmentSsaoQuality.Medium,
            _ => RenderingServer.EnvironmentSsaoQuality.Low,
        };
        // Always half size: looks the same and costs 2.1 ms less at 1440p on an M1 Pro, less than SSAO off.
        RenderingServer.EnvironmentSetSsaoQuality(occlusion, true, 0.5f, 2, 50f, 300f);
        foreach (var node in root.FindChildren("*", nameof(WorldEnvironment), true, false))
        {
            if (((WorldEnvironment)node).Environment is { } environment)
            {
                ApplyTo(environment);
            }
        }
    }

    /// <summary>A viewport's 3D drawing: render scale and anti-aliasing.</summary>
    private void ApplyTo(Viewport viewport, float scale3D)
    {
        viewport.Scaling3DScale = scale3D;
        viewport.Msaa3D = Msaa;
        viewport.ScreenSpaceAA = ScreenSpaceAA;
    }

    private void ApplyTo(Environment environment)
    {
        environment.SsaoEnabled = AmbientOcclusion != Quality.Off;
        environment.SsilEnabled = IndirectLight;
        environment.GlowEnabled = Glow;
        environment.AdjustmentEnabled = !Mathf.IsEqualApprox(Brightness, 1f);
        environment.AdjustmentBrightness = Brightness;
    }

    private static Variant Get(ConfigFile config, string key, Variant fallback) =>
        config.GetValue(Section, key, fallback);

    private static Quality LoadQuality(ConfigFile config, string key, Quality fallback) =>
        (Quality)Mathf.Clamp(Get(config, key, (int)fallback).AsInt32(), 0, (int)Quality.High);
}
