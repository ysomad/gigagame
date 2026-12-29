using System;

using Godot;

namespace Game.UI;

/// <summary>
/// The view through a telescopic sight: black outside a round lens as tall as the screen, darkening towards its rim,
/// and a duplex reticle: thick posts from the rim, thin hairs to a centre dot. Until the sight has settled
/// (<see cref="Show"/>'s steadiness) the reticle sways a little round the centre, where the shot goes. Fades in as the
/// sight comes up: the screen darkens evenly, then the lens shows. Drawn from rectangles and rings only, so nothing
/// has to be triangulated.
/// </summary>
public partial class ScopeOverlay : Control
{
    private const int CircleSegments = 96;
    private const float LensShare = 0.96f;
    private const int VignetteRings = 6;
    private const float VignetteWidth = 0.14f;
    private const float VignetteAlpha = 0.55f;
    private const float PostWidth = 7f;
    private const float TopPostWidth = 2f;
    private const float PostInner = 0.32f;
    private const float HairWidth = 1.5f;
    private const float DotRadius = 2f;
    private const float DriftPixels = 3f;
    private const float DriftPerSecond = 2.3f;
    private static readonly Color Mask = Colors.Black;
    private static readonly Color Reticle = new(0f, 0f, 0f, 0.95f);

    private float _alpha;
    private float _steady = 1f;
    private float _time;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    /// <summary>
    /// Shown at <paramref name="alpha"/> (0 hides it); <paramref name="steady"/> runs from 0 as the sight comes up to
    /// 1 once settled.
    /// </summary>
    public void Show(float alpha, float steady, float delta)
    {
        Visible = alpha > 0f;
        if (!Visible)
        {
            return;
        }

        _alpha = Math.Clamp(alpha, 0f, 1f);
        _time += delta;
        _steady = Math.Clamp(steady, 0f, 1f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_alpha < 1f)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Mask with { A = _alpha });
            return;
        }

        var center = Size / 2f;
        var radius = Size.Y / 2f * LensShare;
        DrawMask(center, radius);
        DrawVignette(center, radius);

        var drift = new Vector2(Mathf.Sin(_time * DriftPerSecond), Mathf.Sin(_time * DriftPerSecond * 1.7f))
            * DriftPixels * (1f - _steady);
        DrawReticle(center + drift, radius, Reticle);
    }

    /// <summary>
    /// The screen less the lens: a black rectangle on each side of the lens's square, and a thick ring from the lens
    /// out past the square's corners.
    /// </summary>
    private void DrawMask(Vector2 center, float radius)
    {
        var color = Mask;
        var left = center.X - radius;
        var right = center.X + radius;
        DrawRect(new Rect2(0f, 0f, left, Size.Y), color);
        DrawRect(new Rect2(right, 0f, Size.X - right, Size.Y), color);
        DrawRect(new Rect2(left, 0f, 2f * radius, center.Y - radius), color);
        DrawRect(new Rect2(left, center.Y + radius, 2f * radius, Size.Y - center.Y - radius), color);
        var ringWidth = radius * (Mathf.Sqrt2 - 1f) + 4f;
        DrawArc(center, radius + ringWidth / 2f, 0f, Mathf.Tau, CircleSegments, color, ringWidth, true);
    }

    /// <summary>Rings inside the rim, darker towards it, so the lens edge looks deep rather than cut.</summary>
    private void DrawVignette(Vector2 center, float radius)
    {
        var ringWidth = radius * VignetteWidth / VignetteRings;
        for (var i = 0; i < VignetteRings; i++)
        {
            var share = (i + 1f) / VignetteRings;
            var color = Mask with { A = VignetteAlpha * share * share };
            var ringRadius = radius * (1f - VignetteWidth) + ringWidth * (i + 0.5f);
            DrawArc(center, ringRadius, 0f, Mathf.Tau, CircleSegments, color, ringWidth + 0.5f, true);
        }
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
