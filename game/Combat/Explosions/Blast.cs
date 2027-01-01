using System;

using Game.Physics;
using Game.Simulation;
using Game.Simulation.Packing;

using Godot;

namespace Game.Combat.Explosions;

/// <summary>
/// What an explosion does to a body around it: whether it reaches (near enough, no wall between), how much of its
/// force is left there, and the push. Shared by every explosion: a gun blowing up and a projectile landing.
/// </summary>
public static class Blast
{
    /// <summary>
    /// The point of <paramref name="target"/> a blast must reach: halfway from the feet to the eye of its stance.
    /// </summary>
    public static Vector3 Point(in PlayerState target) => (target.Position + Aim.Eye(target)) / 2f;

    /// <summary>
    /// Whether <paramref name="target"/> stands within <paramref name="radius"/> of a blast at
    /// <paramref name="center"/>; whether a wall shields it is <see cref="IsShielded"/>.
    /// </summary>
    public static bool IsInRadius(Vector3 center, float radius, in PlayerState target) =>
        center.DistanceSquaredTo(Point(target)) <= radius * radius;

    /// <summary>The map stands between the blast and the target's <see cref="Point"/>.</summary>
    public static bool IsShielded(IPhysicsWorld world, Vector3 center, in PlayerState target) =>
        world.RayCast(center, Point(target), CollisionLayers.World, out _);

    /// <summary>
    /// The share of the blast's force left at <paramref name="target"/>: 1 at the middle, falling off in a straight
    /// line to 0 at <paramref name="radius"/>.
    /// </summary>
    public static float Falloff(Vector3 center, float radius, in PlayerState target) =>
        radius <= 0f ? 0f : Math.Clamp(1f - center.DistanceTo(Point(target)) / radius, 0f, 1f);

    /// <summary>
    /// The push a blast at <paramref name="center"/> gives <paramref name="target"/> at
    /// <paramref name="speed"/> meters per second: away from the middle, straight up from right on top of it.
    /// </summary>
    public static Vector3 Knockback(Vector3 center, in PlayerState target, float speed)
    {
        var away = Point(target) - center;
        var direction = away.LengthSquared() > 1e-6f ? away.Normalized() : Vector3.Up;
        return direction * speed;
    }

    /// <summary>
    /// A living target takes <paramref name="push"/> on top of its own speed, snapped as every tick's state is; the
    /// dead do not move.
    /// </summary>
    public static void Push(ref PlayerState target, Vector3 push)
    {
        if (!target.IsAlive || push == Vector3.Zero)
        {
            return;
        }

        target.Velocity += push;
        StateQuantization.Snap(ref target);
    }
}
