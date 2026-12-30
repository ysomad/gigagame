using Game.Combat.Hits;
using Game.Physics;
using Game.Simulation;

using System;

using Godot;

namespace Game.Combat;

/// <summary>
/// Whom a shot hits and where: a ray against the targets' body parts (<see cref="Hitboxes"/>), stopped by the
/// map. Plain math against the capsules; one ray cast against the map.
/// </summary>
public static class AttackResolver
{
    /// <summary>
    /// Index of the nearest target in <paramref name="targets"/> the shot reaches within <paramref name="range"/>
    /// before the map, or -1. <paramref name="part"/> is the body part it hit; <paramref name="end"/> is where
    /// the shot stopped: on the target, the map, or at its full range.
    /// </summary>
    public static int FindTarget(
        Vector3 eye,
        Vector3 direction,
        float range,
        IPhysicsWorld world,
        ReadOnlySpan<PlayerState> targets,
        out BodyPart part,
        out Vector3 end) =>
        FindTarget(eye, direction, range, 0f, world, targets, null, true, out part, out end);

    /// <summary>
    /// The same for a shot <paramref name="bulletRadius"/> thick (<see cref="Weapons.WeaponStats.BulletRadius"/>),
    /// posing targets through <paramref name="hitboxes"/> (reset for <paramref name="targets"/>) when given; the map
    /// stops it along its middle. Without <paramref name="needsEnd"/> a shot that hits no one casts no ray against
    /// the map and its <paramref name="end"/> is only its full range; a ray that hits someone goes only as far as
    /// them.
    /// </summary>
    public static int FindTarget(
        Vector3 eye,
        Vector3 direction,
        float range,
        float bulletRadius,
        IPhysicsWorld world,
        ReadOnlySpan<PlayerState> targets,
        HitboxCache? hitboxes,
        bool needsEnd,
        out BodyPart part,
        out Vector3 end)
    {
        part = BodyPart.Chest;
        var motion = direction * range;
        var best = -1;
        var bestFraction = float.MaxValue;
        for (var i = 0; i < targets.Length; i++)
        {
            var hit = hitboxes != null
                ? hitboxes.TryHit(i, targets[i], eye, motion, bulletRadius, out var hitPart, out var fraction)
                : Hitboxes.TryHit(targets[i], eye, motion, bulletRadius, out hitPart, out fraction);
            if (hit && fraction < bestFraction)
            {
                best = i;
                bestFraction = fraction;
                part = hitPart;
            }
        }

        if (best < 0 && !needsEnd)
        {
            end = eye + motion;
            return -1;
        }

        var reach = best >= 0 ? bestFraction : 1f;
        var wallFraction = world.RayCast(eye, eye + motion * reach, CollisionLayers.World, out var wall)
            ? wall.Fraction * reach
            : 1f;
        if (best < 0 || wallFraction < bestFraction)
        {
            part = BodyPart.Chest;
            end = eye + motion * wallFraction;
            return -1;
        }

        end = eye + motion * bestFraction;
        return best;
    }

    /// <summary>Where a segment enters a box, 0 to 1; a start inside the box enters at 0.</summary>
    public static bool TryEnter(Vector3 min, Vector3 max, Vector3 from, Vector3 motion, out float fraction)
    {
        var enter = 0f;
        var exit = 1f;
        for (var axis = 0; axis < 3; axis++)
        {
            var start = from[axis];
            var move = motion[axis];
            if (MathF.Abs(move) < 1e-9f)
            {
                if (start < min[axis] || start > max[axis])
                {
                    fraction = 0f;
                    return false;
                }

                continue;
            }

            var toMin = (min[axis] - start) / move;
            var toMax = (max[axis] - start) / move;
            enter = MathF.Max(enter, MathF.Min(toMin, toMax));
            exit = MathF.Min(exit, MathF.Max(toMin, toMax));
        }

        fraction = enter;
        return enter <= exit;
    }
}
