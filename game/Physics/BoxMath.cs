using System;

using Godot;

namespace Game.Physics;

/// <summary>
/// Exact sweeps and overlaps of axis-aligned boxes, shared by the analytic world, player hulls and hits.
/// </summary>
public static class BoxMath
{
    /// <summary>Closer than this counts as touching, not inside.</summary>
    public const float TouchTolerance = 1e-5f;

    /// <summary>
    /// Slab test of a point moving from <paramref name="from"/> by <paramref name="motion"/> against the box
    /// [<paramref name="min"/>, <paramref name="max"/>]. Sweep a shape by growing the box by it (Minkowski sum).
    /// A start inside deeper than the touch tolerance is ignored, so a stuck shape can move out.
    /// </summary>
    public static bool TrySweep(
        Vector3 min,
        Vector3 max,
        Vector3 from,
        Vector3 motion,
        out float fraction,
        out Vector3 normal)
    {
        var enter = float.MinValue;
        var exit = float.MaxValue;
        normal = Vector3.Zero;
        for (var axis = 0; axis < 3; axis++)
        {
            var start = from[axis];
            var move = motion[axis];
            if (MathF.Abs(move) < 1e-9f)
            {
                if (start <= min[axis] || start >= max[axis])
                {
                    fraction = 0f;
                    return false;
                }

                continue;
            }

            var toMin = (min[axis] - start) / move;
            var toMax = (max[axis] - start) / move;
            var near = MathF.Min(toMin, toMax);
            exit = MathF.Min(exit, MathF.Max(toMin, toMax));
            if (near > enter)
            {
                enter = near;
                normal = Axis(axis, move > 0f ? -1f : 1f);
            }
        }

        if (enter > exit || exit <= 0f || enter > 1f || enter * motion.Length() < -TouchTolerance)
        {
            fraction = 0f;
            return false;
        }

        fraction = MathF.Max(enter, 0f);
        return true;
    }

    /// <summary>Whether two boxes share volume; touching faces do not count.</summary>
    public static bool Overlaps(Vector3 minA, Vector3 maxA, Vector3 minB, Vector3 maxB)
    {
        var gap = (minB - maxA).Max(minA - maxB);
        return gap.X < 0f && gap.Y < 0f && gap.Z < 0f;
    }

    private static Vector3 Axis(int axis, float sign)
    {
        var result = Vector3.Zero;
        result[axis] = sign;
        return result;
    }
}
