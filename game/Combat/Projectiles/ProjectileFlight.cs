using Game.Combat.Weapons;
using Game.Movement;
using Game.Physics;
using Game.Simulation;
using Game.Simulation.Packing;

using System;

using Godot;

namespace Game.Combat.Projectiles;

/// <summary>
/// How a projectile flies: straight at its weapon's speed from where it was fired, against the map and the bodies
/// in its way, until it hits one or its time is up. Position is a function of time alone, so the server sweeps it
/// tick by tick while clients draw it at any moment from the same few numbers. Allocates nothing.
/// </summary>
public static class ProjectileFlight
{
    /// <summary>
    /// A projectile fired by <paramref name="shooter"/> (stepped to the input's tick) with
    /// <paramref name="input"/>: from the eye along the aim, flown ahead by its catch-up (<see cref="CatchUpSteps"/>).
    /// </summary>
    public static Projectile Launch(byte id, int ownerSlot, in PlayerState shooter, in PlayerInput input) => new()
    {
        Id = id,
        OwnerEntityId = shooter.EntityId,
        OwnerSlot = ownerSlot,
        Weapon = shooter.Weapon,
        Origin = StateQuantization.SnapPosition(Aim.Eye(shooter)),
        Yaw = input.Yaw,
        Pitch = input.Pitch,
        FireTick = input.Tick,
        CatchUp = CatchUpSteps(input.ViewDelay),
        SweptTick = input.Tick - 1,
    };

    /// <summary>
    /// How far ahead a new projectile is flown, in view delay steps: as far behind as the shooter saw the others
    /// (<see cref="PlayerInput.ViewDelay"/>), up to <see cref="WeaponSettings.ProjectileCatchUpTicks"/>. A projectile
    /// then meets the bodies, as they are now, where the shooter saw it meet them on screen.
    /// </summary>
    public static ushort CatchUpSteps(ushort viewDelay) =>
        (ushort)Math.Min(viewDelay, WeaponSettings.ProjectileCatchUpTicks * PlayerInput.ViewDelayStepsPerTick);

    /// <summary>Meters from its origin at <paramref name="time"/> ticks; 0 before it was there.</summary>
    public static float Distance(in Projectile projectile, double time)
    {
        var stats = WeaponCatalog.Stats(projectile.Weapon);
        var ticks = Math.Clamp(time - projectile.LaunchTime, 0.0, stats.ProjectileLifetimeTicks);
        return (float)(ticks * SimulationRate.TickDt * stats.ProjectileSpeed);
    }

    /// <summary>The farthest it flies before its time is up.</summary>
    public static float MaxDistance(in Projectile projectile)
    {
        var stats = WeaponCatalog.Stats(projectile.Weapon);
        return SimulationRate.ToSeconds(stats.ProjectileLifetimeTicks) * stats.ProjectileSpeed;
    }

    public static Vector3 PositionAt(in Projectile projectile, float distance) =>
        projectile.Origin + projectile.Direction * distance;

    public static Vector3 Position(in Projectile projectile, double time) =>
        PositionAt(projectile, Distance(projectile, time));

    /// <summary>
    /// Flies from <paramref name="fromTime"/> to <paramref name="toTime"/> (ticks) against the map and
    /// <paramref name="targets"/>: true once it explodes, on the nearest body (<paramref name="target"/> its index) or
    /// wall (-1), or in the air when its time is up (-1). <paramref name="impact"/> is where; its owner's body is
    /// never in its way.
    /// </summary>
    public static bool Step(
        in Projectile projectile,
        double fromTime,
        double toTime,
        IPhysicsWorld world,
        ReadOnlySpan<PlayerState> targets,
        out int target,
        out Vector3 impact)
    {
        var from = Distance(projectile, fromTime);
        var to = Distance(projectile, toTime);
        if (Sweep(projectile, from, to, world, targets, out target, out var hit))
        {
            impact = PositionAt(projectile, hit);
            return true;
        }

        impact = PositionAt(projectile, to);
        return to >= MaxDistance(projectile);
    }

    /// <summary>
    /// The nearest body or wall between <paramref name="from"/> and <paramref name="to"/> meters along its flight:
    /// a body's box grown by the projectile's radius, the map along its middle. <paramref name="distance"/> is where
    /// it hit.
    /// </summary>
    public static bool Sweep(
        in Projectile projectile,
        float from,
        float to,
        IPhysicsWorld world,
        ReadOnlySpan<PlayerState> targets,
        out int target,
        out float distance)
    {
        target = -1;
        distance = to;
        if (to <= from)
        {
            return false;
        }

        var direction = projectile.Direction;
        var start = PositionAt(projectile, from);
        var motion = direction * (to - from);
        var grow = Vector3.One * WeaponCatalog.Stats(projectile.Weapon).ProjectileRadius;
        var nearest = 1f;
        for (var i = 0; i < targets.Length; i++)
        {
            if (!targets[i].IsAlive || targets[i].EntityId == projectile.OwnerEntityId)
            {
                continue;
            }

            var hull = PlayerHull.Of(targets[i]);
            if (AttackResolver.TryEnter(hull.Min - grow, hull.Max + grow, start, motion, out var fraction)
                && fraction < nearest)
            {
                target = i;
                nearest = fraction;
            }
        }

        if (world.RayCast(start, start + motion * nearest, CollisionLayers.World, out var wall))
        {
            target = -1;
            nearest *= wall.Fraction;
        }
        else if (target < 0)
        {
            return false;
        }

        distance = from + (to - from) * nearest;
        return true;
    }
}
