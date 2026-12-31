using Game.Combat.Weapons;
using Game.Simulation;

using Godot;

namespace Game.Combat.Projectiles;

/// <summary>
/// A projectile in flight, as it goes on the wire: a straight line from <see cref="Origin"/> along the aim it was
/// fired with, at its weapon's speed, passing the origin at <see cref="LaunchTime"/>. Everything else about it
/// follows (<see cref="ProjectileFlight"/>), so clients draw it without hearing from the server again until it
/// explodes. <see cref="OwnerSlot"/> and <see cref="SweptTick"/> are the server's own bookkeeping.
/// </summary>
public struct Projectile
{
    /// <summary>Unique among projectiles in flight; wraps.</summary>
    public byte Id { get; set; }

    public int OwnerEntityId { get; set; }

    public WeaponId Weapon { get; set; }

    /// <summary>The shooter's eye at <see cref="FireTick"/>, snapped as positions on the wire are.</summary>
    public Vector3 Origin { get; set; }

    public ushort Yaw { get; set; }

    public short Pitch { get; set; }

    /// <summary>The tick of the input that fired it.</summary>
    public long FireTick { get; set; }

    /// <summary>
    /// How far ahead it was flown at once to make up for its shooter's lag, in
    /// 1/<see cref="PlayerInput.ViewDelayStepsPerTick"/> ticks (<see cref="ProjectileFlight.CatchUpSteps"/>).
    /// </summary>
    public ushort CatchUp { get; set; }

    /// <summary>Server only: whose slot fired it.</summary>
    public int OwnerSlot { get; set; }

    /// <summary>Server only: the tick it has been swept against the map and bodies up to.</summary>
    public long SweptTick { get; set; }

    /// <summary>When, in ticks, it was at <see cref="Origin"/>: its fire tick less its catch-up.</summary>
    public readonly double LaunchTime => FireTick - CatchUp / (double)PlayerInput.ViewDelayStepsPerTick;

    public readonly Vector3 Direction => Aim.Direction(Yaw, Pitch);
}
