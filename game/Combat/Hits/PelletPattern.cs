using System;

using Godot;

namespace Game.Combat.Hits;

/// <summary>
/// Where each pellet of one shot goes: a fixed pattern, no randomness, so the shooter's own tracers, the server's
/// rays and other players' tracers all agree. Pellet 0 flies down the aim; the rest go round it in two rings,
/// alternating between half and the full spread.
/// </summary>
public static class PelletPattern
{
    private const float InnerRing = 0.5f;

    /// <summary>
    /// Unit direction of pellet <paramref name="index"/> of <paramref name="count"/>, around the unit
    /// <paramref name="aim"/>, the outer ring <paramref name="spreadDegrees"/> off it.
    /// </summary>
    public static Vector3 Direction(Vector3 aim, int index, int count, float spreadDegrees)
    {
        if (index == 0 || count <= 1 || spreadDegrees <= 0f)
        {
            return aim;
        }

        var ring = index % 2 == 1 ? InnerRing : 1f;
        var turn = MathF.Tau * (index - 1) / (count - 1);
        return Around(aim, MathF.Tan(Mathf.DegToRad(spreadDegrees)) * ring, turn);
    }

    /// <summary>
    /// The unit <paramref name="aim"/> tipped <paramref name="offset"/> (the tangent of the angle) toward the side
    /// <paramref name="turn"/> radians round it, counted from the right, up first.
    /// </summary>
    public static Vector3 Around(Vector3 aim, float offset, float turn)
    {
        var side = MathF.Abs(aim.Y) > 0.99f ? Vector3.Right : Vector3.Up.Cross(aim).Normalized();
        var up = aim.Cross(side);
        var (sin, cos) = MathF.SinCos(turn);
        return (aim + (side * cos + up * sin) * offset).Normalized();
    }
}
