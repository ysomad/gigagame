using Game.Combat;
using Game.Combat.Weapons;
using Game.Simulation.Poses;

using Godot;

namespace Game.Simulation;

/// <summary>
/// Networked state of one player: everything a step reads, so a replay starts exact. Tick fields are
/// absolute ticks, 0 when not set; a step clears those already passed, so equal states compare equal.
/// </summary>
public struct PlayerState
{
    /// <summary>How many <see cref="SpawnSerial"/> values there are before it wraps.</summary>
    public const int SpawnSerials = 8;

    public int EntityId { get; set; }

    /// <summary>The character played as, set on joining; picks the hitboxes.</summary>
    public BodyId Body { get; set; }

    /// <summary>Feet: the bottom center of the hull.</summary>
    public Vector3 Position { get; set; }

    public Vector3 Velocity { get; set; }

    public ushort Yaw { get; set; }

    /// <summary>Buttons held last tick; a jump or a shot needs a new press.</summary>
    public InputButtons HeldButtons { get; set; }

    public Stance Stance { get; set; }

    /// <summary>A Sprint press before this tick starts a slide: set when Sprint is let go while sprinting.</summary>
    public long SlideTapUntilTick { get; set; }

    /// <summary>No slide starts before this tick: set when a slide ends, 0 once passed.</summary>
    public long SlideReadyTick { get; set; }

    /// <summary>A slide keeps its low friction until this tick: set when it starts, 0 once passed or ended.</summary>
    public long SlideEasyUntilTick { get; set; }

    /// <summary>When the crouch cost owed for crouch spam is paid off; 0 when nothing is owed.</summary>
    public long CrouchOwedUntilTick { get; set; }

    public LifeState LifeState { get; set; }

    /// <summary>Sent only to the owner.</summary>
    public int Health { get; set; }

    /// <summary>Server only: the dead player comes back from this tick on.</summary>
    public long RespawnTick { get; set; }

    /// <summary>
    /// Counts spawns, wrapping at <see cref="SpawnSerials"/>; interpolation never blends two lives. Lives last
    /// seconds, so neighbouring snapshots and the lag compensation window never see it come round.
    /// </summary>
    public byte SpawnSerial { get; set; }

    /// <summary>The weapon in hand.</summary>
    public WeaponId Weapon { get; set; }

    public int Ammo { get; set; }

    /// <summary>No shot or reload start before this tick.</summary>
    public long NextAttackTick { get; set; }

    /// <summary>The weapon is full again at this tick.</summary>
    public long ReloadEndTick { get; set; }

    /// <summary>Aiming down the weapon's sights: the view zooms; others see the aim pose.</summary>
    public bool Scoped { get; set; }

    /// <summary>Where the body is in its clips; the hitboxes take their shape from it.</summary>
    public PlayerPose Pose { get; set; }

    public readonly bool JumpHeld => (HeldButtons & InputButtons.Jump) != 0;

    public readonly bool IsAlive => LifeState == LifeState.Alive;

    public readonly bool IsReloading => ReloadEndTick != 0;
}
