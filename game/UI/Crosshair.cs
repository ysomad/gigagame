using System;

using Godot;

namespace Game.UI;

/// <summary>
/// A white dot in the middle of the screen in a faint ring as wide as the shot may stray, a hit marker over it when the
/// server confirms a hit (four thin diagonal ticks around a gap that show at once and fade: white, red for a kill), and
/// a mark on a ring pointing where damage came from. The marker and the mark are drawn unseen in the first frames, so
/// the GPU builds their pipelines before a fight: built on the first hit, they froze it.
/// </summary>
public partial class Crosshair : Control
{
    private const float DotRadius = 1.25f;
    private const float OutlineWidth = 0.75f;
    private const float MarkerGap = 6f;
    private const float MarkerLength = 8f;
    private const float MarkerWidth = 1.25f;
    private const float MarkerOutline = 0.5f;
    private const float MarkerFadeSeconds = 0.1f;
    private const float HitMarkerSeconds = 0.25f;
    private const float DamageSeconds = 0.8f;
    private const float DamageRingRadius = 80f;
    private const float MinSpreadRadius = 4f;
    private const float SpreadRedrawPixels = 0.5f;
    private const float SpreadWidth = 1f;
    private const int SpreadSegments = 48;
    private static readonly Color SpreadColor = new(1f, 1f, 1f, 0.45f);
    private static readonly Color KillColor = Ui.Danger;
    private static readonly Color OutlineColor = new(0f, 0f, 0f, 0.6f);
    private static readonly Color MarkerOutlineColor = new(0f, 0f, 0f, 0.35f);

    /// <summary>Frames that draw the marker and the mark unseen; more than one in case the first is skipped.</summary>
    private int _warmUpFrames = 3;

    private bool _dotHidden;

    /// <summary>Pixels from the centre a shot may land now; a faint ring shows it from the hip.</summary>
    private float _spreadRadius;

    private float _hitMarkerLeft;
    private Color _hitMarkerColor = Colors.White;
    private float _damageLeft;
    private float _damageAngle;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ShowHit()
    {
        _hitMarkerLeft = HitMarkerSeconds;
        _hitMarkerColor = Colors.White;
        QueueRedraw();
    }

    /// <summary>The own attack killed someone: the marker shows again, red.</summary>
    public void ShowKill()
    {
        _hitMarkerLeft = HitMarkerSeconds;
        _hitMarkerColor = KillColor;
        QueueRedraw();
    }

    /// <summary>Hides the dot while the sights aim; hit and damage marks still show.</summary>
    public void ShowDot(bool visible)
    {
        if (_dotHidden == visible)
        {
            _dotHidden = !visible;
            QueueRedraw();
        }
    }

    /// <summary>
    /// The ring at <paramref name="radius"/> pixels; under <see cref="MinSpreadRadius"/> it is not drawn.
    /// </summary>
    public void ShowSpread(float radius)
    {
        if (Mathf.Abs(radius - _spreadRadius) > SpreadRedrawPixels)
        {
            _spreadRadius = radius;
            QueueRedraw();
        }
    }

    /// <summary><paramref name="screenAngle"/> in radians, 0 straight ahead (up on screen), clockwise.</summary>
    public void ShowDamage(float screenAngle)
    {
        _damageLeft = DamageSeconds;
        _damageAngle = screenAngle;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_warmUpFrames > 0)
        {
            _warmUpFrames--;
            QueueRedraw();
        }

        if (_hitMarkerLeft <= 0f && _damageLeft <= 0f)
        {
            return;
        }

        _hitMarkerLeft -= (float)delta;
        _damageLeft -= (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var center = Size / 2f;

        // The dark ring keeps the dot visible on bright walls.
        if (!_dotHidden)
        {
            DrawCircle(center, DotRadius + OutlineWidth, OutlineColor);
            DrawCircle(center, DotRadius, Colors.White);
            if (_spreadRadius >= MinSpreadRadius)
            {
                DrawArc(center, _spreadRadius, 0f, Mathf.Tau, SpreadSegments, OutlineColor, SpreadWidth + 1f, true);
                DrawArc(center, _spreadRadius, 0f, Mathf.Tau, SpreadSegments, SpreadColor, SpreadWidth, true);
            }
        }

        var warmingUp = _warmUpFrames > 0;
        if (_hitMarkerLeft > 0f || warmingUp)
        {
            DrawHitMarker(center, _hitMarkerLeft <= 0f ? 0f : 1f);
        }

        if (_damageLeft > 0f || warmingUp)
        {
            var alpha = Math.Clamp(_damageLeft / DamageSeconds, 0f, 1f);
            DrawDamageMark(center, Ui.Danger with { A = alpha });
        }
    }

    /// <summary>Full at once, fades in the last moments; zero visibility draws it unseen.</summary>
    private void DrawHitMarker(Vector2 center, float visibility)
    {
        var alpha = visibility * Math.Clamp(_hitMarkerLeft / MarkerFadeSeconds, 0f, 1f);
        var inner = MarkerGap;
        var outer = MarkerGap + MarkerLength;
        var outline = MarkerOutlineColor with { A = MarkerOutlineColor.A * alpha };
        var color = _hitMarkerColor with { A = alpha };
        DrawTicks(center, inner - MarkerOutline, outer + MarkerOutline, outline, MarkerWidth + 2f * MarkerOutline);
        DrawTicks(center, inner, outer, color, MarkerWidth);
    }

    /// <summary>Four diagonal strokes from <paramref name="inner"/> to <paramref name="outer"/> off center.</summary>
    private void DrawTicks(Vector2 center, float inner, float outer, Color color, float width)
    {
        var diagonal = 1f / Mathf.Sqrt2;
        for (var corner = 0; corner < 4; corner++)
        {
            var direction = new Vector2(corner % 2 == 0 ? -diagonal : diagonal, corner < 2 ? -diagonal : diagonal);
            DrawLine(center + direction * inner, center + direction * outer, color, width, true);
        }
    }

    private void DrawDamageMark(Vector2 center, Color color)
    {
        var start = _damageAngle - 0.35f - Mathf.Pi / 2f;
        DrawArc(center, DamageRingRadius, start, start + 0.7f, 16, color, 6f);
    }
}
