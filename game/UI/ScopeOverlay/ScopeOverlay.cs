using System;

using Godot;

namespace Game.UI;

/// <summary>
/// The view through a telescopic sight: black outside a round lens as tall as the screen, darkening towards its rim,
/// and a duplex reticle: thick posts from the rim, thin hairs to a centre dot. Until the sight has settled
/// (<see cref="Show"/>'s steadiness) the reticle sways a little round the centre, where the shot goes. Fades in as the
/// sight comes up: the screen darkens evenly, then the lens shows. The mask is <c>ScopeMask.gdshader</c> on a
/// rectangle behind the reticle, drawn unseen in the first frames so the GPU builds its pipeline before the first
/// scope.
/// </summary>
public partial class ScopeOverlay : Control
{
    private const string ScenePath = "res://UI/ScopeOverlay/ScopeOverlay.tscn";
    private const float LensShare = 0.96f;
    private const float PostWidth = 7f;
    private const float TopPostWidth = 2f;
    private const float PostInner = 0.32f;
    private const float HairWidth = 1.5f;
    private const float DotRadius = 2f;
    private const float DriftPixels = 3f;
    private const float DriftPerSecond = 2.3f;
    private static readonly Color Reticle = new(0f, 0f, 0f, 0.95f);
    private static readonly StringName AlphaParameter = "alpha";
    private static readonly StringName AspectParameter = "aspect";

    private ShaderMaterial _maskMaterial = null!;

    /// <summary>Frames that draw the mask unseen; more than one in case the first is skipped.</summary>
    private int _warmUpFrames = 3;

    private float _alpha;
    private float _steady = 1f;
    private float _time;

    public static ScopeOverlay Create() => GD.Load<PackedScene>(ScenePath).Instantiate<ScopeOverlay>();

    public override void _Ready()
    {
        // The reticle is drawn at the same share of the height, so the lens size lives here, not in the shader.
        _maskMaterial = (ShaderMaterial)GetNode<ColorRect>("%Mask").Material;
        _maskMaterial.SetShaderParameter("lens_share", LensShare);
    }

    /// <summary>
    /// Shown at <paramref name="alpha"/> (0 hides it); <paramref name="steady"/> runs from 0 as the sight comes up to
    /// 1 once settled.
    /// </summary>
    public void Show(float alpha, float steady, float delta)
    {
        _alpha = Math.Clamp(alpha, 0f, 1f);
        Visible = _alpha > 0f || _warmUpFrames > 0;
        _warmUpFrames = Math.Max(_warmUpFrames - 1, 0);
        if (!Visible)
        {
            return;
        }

        _time += delta;
        _steady = Math.Clamp(steady, 0f, 1f);
        _maskMaterial.SetShaderParameter(AlphaParameter, _alpha);
        _maskMaterial.SetShaderParameter(AspectParameter, Size.Y > 0f ? Size.X / Size.Y : 1f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_alpha < 1f)
        {
            return;
        }

        var center = Size / 2f;
        var radius = Size.Y / 2f * LensShare;
        var drift = new Vector2(Mathf.Sin(_time * DriftPerSecond), Mathf.Sin(_time * DriftPerSecond * 1.7f))
            * DriftPixels * (1f - _steady);
        DrawReticle(center + drift, radius, Reticle);
    }

    /// <summary>Thick posts from the rim (a thin one from the top), thin hairs between, a dot at the aim.</summary>
    private void DrawReticle(Vector2 aim, float radius, Color color)
    {
        var inner = radius * PostInner;
        DrawLine(new Vector2(aim.X - radius, aim.Y), new Vector2(aim.X - inner, aim.Y), color, PostWidth);
        DrawLine(new Vector2(aim.X + inner, aim.Y), new Vector2(aim.X + radius, aim.Y), color, PostWidth);
        DrawLine(new Vector2(aim.X, aim.Y + inner), new Vector2(aim.X, aim.Y + radius), color, PostWidth);
        DrawLine(new Vector2(aim.X, aim.Y - radius), new Vector2(aim.X, aim.Y - inner), color, TopPostWidth);
        DrawLine(new Vector2(aim.X - inner, aim.Y), new Vector2(aim.X + inner, aim.Y), color, HairWidth);
        DrawLine(new Vector2(aim.X, aim.Y - inner), new Vector2(aim.X, aim.Y + inner), color, HairWidth);
        DrawCircle(aim, DotRadius, color);
    }
}
