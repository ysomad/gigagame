using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Physics;
using Game.Simulation;

using System;

using Godot;

namespace Game.Tests.Fakes;

/// <summary>Short-hand for driving players in movement and combat tests.</summary>
public static class Moves
{
    public const sbyte Full = PlayerInput.AxisMax;
    public const int OneSecond = SimulationRate.TicksPerSecond;

    /// <summary>Yaw that faces +Z; yaw 0 faces -Z.</summary>
    public const ushort FacePlusZ = 32768;

    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);

    /// <summary>A player dropped just above <paramref name="feet"/> and left to land, with a full pistol.</summary>
    public static PlayerState Settled(IPhysicsWorld world, Vector3 feet, int entityId = 1, ushort yaw = 0)
    {
        var state = new PlayerState
        {
            EntityId = entityId,
            Position = feet + new Vector3(0f, 0.1f, 0f),
            Yaw = yaw,
            Health = WeaponSettings.MaxHealth,
            Ammo = Pistol.Magazine,
        };
        for (var i = 0; i < OneSecond / 2; i++)
        {
            PlayerMovement.Step(ref state, new PlayerInput(i, 0, 0, yaw), world);
        }

        return state;
    }

    /// <summary>Runs <paramref name="ticks"/> ticks from <paramref name="firstTick"/> with one input.</summary>
    public static long Run(
        ref PlayerState state,
        IPhysicsWorld world,
        in PlayerInput input,
        int ticks,
        long firstTick = 1,
        ReadOnlySpan<PlayerHull> others = default)
    {
        var tick = firstTick;
        for (var i = 0; i < ticks; i++, tick++)
        {
            PlayerSimulation.Step(ref state, input.WithTick(tick), new CollisionScene(world, others, state.EntityId));
        }

        return tick;
    }

    /// <summary>
    /// Sprint held, let go and pressed again, a tick each, moving <paramref name="forward"/>: starts a slide
    /// from a fast enough sprint. Returns the tick after.
    /// </summary>
    public static long SlideTap(
        ref PlayerState state,
        IPhysicsWorld world,
        sbyte forward,
        ushort yaw,
        long firstTick,
        ReadOnlySpan<PlayerHull> others = default)
    {
        var tick = Run(ref state, world, Input(forward, yaw, InputButtons.Sprint), 1, firstTick, others);
        tick = Run(ref state, world, Input(forward, yaw), 1, tick, others);
        return Run(ref state, world, Input(forward, yaw, InputButtons.Sprint), 1, tick, others);
    }

    public static PlayerInput Input(sbyte forward, ushort yaw, InputButtons buttons = InputButtons.None) =>
        new(0, forward, 0, yaw, 0, buttons);

    public static float Horizontal(Vector3 velocity) => PlayerMovement.HorizontalSpeed(velocity);

    /// <summary>On the floor at sprint speed towards -Z, one second after <paramref name="startZ"/>.</summary>
    public static PlayerState Sprinting(IPhysicsWorld world, out long tick, float startZ = 0f)
    {
        var state = Settled(world, new Vector3(0f, 0f, startZ));
        tick = Run(ref state, world, Input(Full, 0, InputButtons.Sprint), OneSecond);
        return state;
    }
}
