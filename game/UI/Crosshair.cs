using System;

using Godot;

namespace Game.UI;

/// <summary>
/// A white dot in the middle of the screen, a hit marker over it when the server confirms a hit (four
/// outlined diagonal ticks that pop out and fade: yellow for a head, red for a kill), and a mark on a ring
/// pointing where damage came from. The marker and the mark are drawn unseen in the
/// first frames, so the GPU builds their pipelines before a fight: built on the first hit, they froze it.
/// </summary>
public partial class Crosshair : Control
{
    private const float DotRadius = 1.25f;
    private const float OutlineWidth = 0.75f;
    private const float MarkerGap = 5f;
    private const float MarkerLength = 8f;
    private const float MarkerWidth = 2.5f;
    private const float MarkerOutline = 1.5f;
    private const float MarkerPopScale = 1.4f;
    private const float MarkerPopSeconds = 0.06f;
    private const float MarkerFadeSeconds = 0.12f;
    private const float HitMarkerSeconds = 0.3f;
    private const float DamageSeconds = 0.8f;
    private const float DamageRingRadius = 80f;
    private static readonly Color HeadColor = new(1f, 0.85f, 0.2f);
    private static readonly Color KillColor = Ui.Danger;
    private static readonly Color OutlineColor = new(0f, 0f, 0f, 0.6f);

    /// <summary>Frames that draw the marker and the mark unseen; more than one in case the first is skipped.</summary>
    private int _warmUpFrames = 3;

    private bool _dotHidden;

    private float _hitMarkerLeft;
    private Color _hitMarkerColor = Colors.White;
    private float _damageLeft;
    private float _damageAngle;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ShowHit(bool head)
    {
        _hitMarkerLeft = HitMarkerSeconds;
        _hitMarkerColor = head ? HeadColor : Colors.White;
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

    /// <summary>
    /// Pops out from bigger in the first moments, fades in the last; zero visibility draws it unseen.
    /// </summary>
    private void DrawHitMarker(Vector2 center, float visibility)
    {
        var shown = HitMarkerSeconds - _hitMarkerLeft;
        var pop = Mathf.Lerp(MarkerPopScale, 1f, Math.Clamp(shown / MarkerPopSeconds, 0f, 1f));
        var alpha = visibility * Math.Clamp(_hitMarkerLeft / MarkerFadeSeconds, 0f, 1f);
        var inner = MarkerGap * pop;
        var outer = (MarkerGap + MarkerLength) * pop;
        var outline = OutlineColor with { A = OutlineColor.A * alpha };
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
