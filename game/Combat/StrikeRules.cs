using Game.Combat.Weapons;
using Game.Movement;
using Game.Physics;
using Game.Simulation;
using Game.Simulation.Packing;

using System;

using Godot;

namespace Game.Combat;

/// <summary>
/// What a strike (a blow with whatever is in hand) does to whom it reaches, besides the damage
/// (<see cref="DamageRules.Damage"/>).
/// </summary>
public static class StrikeRules
{
    /// <summary>A fist, knuckles up: white shapes in a 24 unit square, as a skill's icon is.</summary>
    public const string Icon =
        "<g fill='#fff'><rect x='5' y='4' width='3.3' height='8' rx='1.6'/>"
        + "<rect x='8.8' y='3.5' width='3.3' height='8' rx='1.6'/>"
        + "<rect x='12.6' y='4' width='3.3' height='8' rx='1.6'/>"
        + "<rect x='16.4' y='5' width='3.1' height='7' rx='1.5'/>"
        + "<rect x='5' y='9.5' width='14.5' height='9' rx='3'/>"
        + "<rect x='2.5' y='10.5' width='7' height='4' rx='2'/>"
        + "<rect x='7.5' y='18' width='9.5' height='4.5' rx='1'/></g>";

    /// <summary>
    /// Index of the nearest target in <paramref name="targets"/> a strike from <paramref name="eye"/> along
    /// <paramref name="aim"/> lands on, or -1: its reach swept by <see cref="WeaponSettings.StrikeRadius"/> meets the
    /// target's body box (<see cref="PlayerHull"/>, not the hitboxes), and the map does not stand between the eye and
    /// the body. <paramref name="end"/> is where it landed, or its full reach. Allocates nothing.
    /// </summary>
    public static int FindTarget(
        Vector3 eye, Vector3 aim, IPhysicsWorld world, ReadOnlySpan<PlayerState> targets, out Vector3 end)
    {
        var motion = aim * WeaponSettings.StrikeRange;
        var grow = Vector3.One * WeaponSettings.StrikeRadius;
        var best = -1;
        var bestFraction = float.MaxValue;
        for (var i = 0; i < targets.Length; i++)
        {
            var hull = PlayerHull.Of(targets[i]);
            if (AttackResolver.TryEnter(hull.Min - grow, hull.Max + grow, eye, motion, out var fraction)
                && fraction < bestFraction && !world.RayCast(eye, BodyPoint(hull, eye), CollisionLayers.World, out _))
            {
                best = i;
                bestFraction = fraction;
            }
        }

        end = best >= 0 ? BodyPoint(PlayerHull.Of(targets[best]), eye) : eye + motion;
        return best;
    }

    /// <summary>The middle of the body at the striker's eye height, kept inside the box.</summary>
    private static Vector3 BodyPoint(in PlayerHull hull, Vector3 eye)
    {
        var y = Math.Clamp(eye.Y, hull.Min.Y, hull.Max.Y);
        return new Vector3(hull.Feet.X, y, hull.Feet.Z);
    }

    /// <summary>
    /// The push a strike along <paramref name="aim"/> gives: along the ground the way the striker looks, and up.
    /// Looking straight up or down still pushes up, never along nothing.
    /// </summary>
    public static Vector3 Knockback(Vector3 aim)
    {
        var flat = new Vector3(aim.X, 0f, aim.Z);
        var along = flat.LengthSquared() > 1e-6f ? flat.Normalized() * WeaponSettings.StrikeKnockback : Vector3.Zero;
        return along + Vector3.Up * WeaponSettings.StrikeLift;
    }

    /// <summary>
    /// A living victim takes the push on top of their own speed, snapped as every tick's state is; the dead do not
    /// move.
    /// </summary>
    public static void Push(ref PlayerState victim, Vector3 aim)
    {
        if (!victim.IsAlive)
        {
            return;
        }

        victim.Velocity += Knockback(aim);
        StateQuantization.Snap(ref victim);
    }
}
