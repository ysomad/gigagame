using System;
using System.Collections.Generic;

using Godot;

namespace Game.Physics;

/// <summary>
/// Exact physics queries against axis-aligned boxes and half-spaces, for box shapes and rays.
/// Tests use it as the physics world; the game uses it to check the Jolt adapter gives the same
/// answers. Queries allocate nothing; only <c>Add...</c> does.
/// </summary>
public sealed class AnalyticPhysicsWorld : IPhysicsWorld
{
    private readonly List<Solid> _boxes = new();
    private readonly List<HalfSpace> _halfSpaces = new();

    public void AddBox(Vector3 center, Vector3 halfExtents)
    {
        _boxes.Add(new Solid(center - halfExtents, center + halfExtents));
    }

    /// <summary>
    /// Everything below the plane through <paramref name="point"/> with <paramref name="normal"/> is solid.
    /// </summary>
    public void AddHalfSpace(Vector3 normal, Vector3 point)
    {
        var unit = normal.Normalized();
        _halfSpaces.Add(new HalfSpace(unit, unit.Dot(point)));
    }

    public bool RayCast(Vector3 from, Vector3 to, uint collisionMask, out PhysicsHit hit)
    {
        return Cast(Vector3.Zero, from, to - from, collisionMask, out hit);
    }

    public bool ShapeCast(
        in ShapeDescription shape,
        Vector3 from,
        Vector3 motion,
        uint collisionMask,
        out PhysicsHit hit)
    {
        return Cast(shape.HalfExtents, from, motion, collisionMask, out hit);
    }

    public bool Overlaps(in ShapeDescription shape, Vector3 position, uint collisionMask) =>
        (collisionMask & CollisionLayers.World) != 0 && Overlaps(shape.HalfExtents, position);

    private bool Overlaps(Vector3 halfExtents, Vector3 center)
    {
        for (var i = 0; i < _boxes.Count; i++)
        {
            var box = _boxes[i];
            if (BoxMath.Overlaps(box.Min, box.Max, center - halfExtents, center + halfExtents))
            {
                return true;
            }
        }

        for (var i = 0; i < _halfSpaces.Count; i++)
        {
            if (Gap(_halfSpaces[i], halfExtents, center) < 0f)
            {
                return true;
            }
        }

        return false;
    }

    private bool Cast(Vector3 halfExtents, Vector3 from, Vector3 motion, uint collisionMask, out PhysicsHit hit)
    {
        var bestFraction = float.MaxValue;
        var bestNormal = Vector3.Zero;
        if ((collisionMask & CollisionLayers.World) != 0)
        {
            CastBoxes(halfExtents, from, motion, ref bestFraction, ref bestNormal);
            CastHalfSpaces(halfExtents, from, motion, ref bestFraction, ref bestNormal);
        }

        if (bestFraction > 1f)
        {
            hit = default;
            return false;
        }

        hit = new PhysicsHit(from + motion * bestFraction, bestNormal, bestFraction, PhysicsHit.WorldEntityId);
        return true;
    }

    private void CastBoxes(Vector3 halfExtents, Vector3 from, Vector3 motion, ref float best, ref Vector3 normal)
    {
        for (var i = 0; i < _boxes.Count; i++)
        {
            var box = _boxes[i];
            var min = box.Min - halfExtents;
            var max = box.Max + halfExtents;
            if (BoxMath.TrySweep(min, max, from, motion, out var fraction, out var hitNormal) && fraction < best)
            {
                best = fraction;
                normal = hitNormal;
            }
        }
    }

    private void CastHalfSpaces(Vector3 halfExtents, Vector3 from, Vector3 motion, ref float best, ref Vector3 normal)
    {
        for (var i = 0; i < _halfSpaces.Count; i++)
        {
            var plane = _halfSpaces[i];
            var gap = Gap(plane, halfExtents, from);
            var approach = plane.Normal.Dot(motion);
            if (gap < -BoxMath.TouchTolerance || approach >= 0f || gap + approach > 0f)
            {
                continue;
            }

            var fraction = MathF.Max(gap, 0f) / -approach;

            if (fraction < best)
            {
                best = fraction;
                normal = plane.Normal;
            }
        }
    }

    /// <summary>Distance from the shape to the plane; negative when it crosses it.</summary>
    private static float Gap(in HalfSpace plane, Vector3 halfExtents, Vector3 center)
    {
        var reach = halfExtents.Dot(plane.Normal.Abs());
        return plane.Normal.Dot(center) - plane.Distance - reach;
    }

    private readonly record struct Solid(Vector3 Min, Vector3 Max);

    private readonly record struct HalfSpace(Vector3 Normal, float Distance);
}
