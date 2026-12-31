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
    /// <summary>A footprint, sole and toes: white shapes in a 24 unit square, as a skill's icon is.</summary>
    public const string Icon =
        "<g fill='#fff'><path d='M7 11.5C6.8 9.2 9 8.3 12 8.6C15.6 9 18.3 10.6 18 13.6C17.8 16 15.6 17 15.1 19.5"
        + "C14.7 21.7 13.1 23 11 23C8.6 23 7.3 21.3 7.7 18.8C8 16.6 7.2 14.2 7 11.5Z'/>"
        + "<ellipse cx='8.6' cy='4.9' rx='2.2' ry='2.6'/><circle cx='12.4' cy='4.3' r='1.55'/>"
        + "<circle cx='15.2' cy='5.3' r='1.4'/><circle cx='17.5' cy='7.1' r='1.25'/>"
        + "<circle cx='19.1' cy='9.6' r='1.1'/></g>";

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
