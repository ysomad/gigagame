using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using System;

using Godot;

namespace Game.Combat.Pickups;

/// <summary>
/// Weapons on the map: one in reach whose slot the player has no weapon in is taken on touch into the holster
/// (<see cref="PlayerCombat.Holster"/>); otherwise pressing the use key takes it in hand, replacing the weapon of
/// its slot (<see cref="PlayerCombat.PickUp"/>). Magazine full either way; it comes back after
/// <see cref="WeaponSettings.PickupRespawnTicks"/>. Decided by the server, which sends what is on the map in
/// snapshots; the owner's new weapon reaches them as any server correction does.
/// </summary>
public static class PickupRules
{
    /// <summary>The most pickups a map may have: their state goes in every snapshot.</summary>
    public const int MaxPickups = 32;

    /// <summary>How far the weapon floats above its marker, where it is drawn and touched.</summary>
    public const float FloatHeight = 0.6f;

    /// <summary>The hull touches the weapon closer than this.</summary>
    private const float Reach = 1.2f;

    /// <param name="readyTick">The tick the pickup is back at; from then on it lies there.</param>
    public static PickupRefusal WhyCannotPickUp(
        in PlayerState player, in WeaponPickup pickup, long readyTick, long tick)
    {
        if (!player.IsAlive)
        {
            return PickupRefusal.Dead;
        }

        if (tick < readyTick)
        {
            return PickupRefusal.NotReady;
        }

        return IsInReach(player, pickup) ? PickupRefusal.None : PickupRefusal.OutOfReach;
    }

    public static bool CanPickUp(in PlayerState player, in WeaponPickup pickup, long readyTick, long tick) =>
        WhyCannotPickUp(player, pickup, readyTick, tick) == PickupRefusal.None;

    public static bool IsReady(long readyTick, long tick) => tick >= readyTick;

    /// <summary>The player carries no weapon of <paramref name="weapon"/>'s slot, in hand or holstered.</summary>
    public static bool IsSlotFree(in PlayerState player, WeaponId weapon)
    {
        var slot = WeaponCatalog.SlotOf(weapon);
        return WeaponCatalog.SlotOf(player.Weapon) != slot
            && !(player.HasHolstered && WeaponCatalog.SlotOf(player.HolsteredWeapon) == slot);
    }

    /// <summary>Taken on touch: it could be picked up and its slot is free.</summary>
    public static bool TakesOnTouch(in PlayerState player, in WeaponPickup pickup, long readyTick, long tick) =>
        IsSlotFree(player, pickup.Weapon) && CanPickUp(player, pickup, readyTick, tick);

    /// <summary>Takes <paramref name="pickup"/> on touch into the holster; returns the tick it is back at.</summary>
    public static long Holster(ref PlayerState player, in WeaponPickup pickup, long tick)
    {
        PlayerCombat.Holster(ref player, pickup.Weapon);
        return tick + WeaponSettings.PickupRespawnTicks;
    }

    /// <summary>Takes <paramref name="pickup"/> in hand with the use key; returns the tick it is back at.</summary>
    public static long PickUp(ref PlayerState player, in WeaponPickup pickup, long tick)
    {
        PlayerCombat.PickUp(ref player, pickup.Weapon);
        return tick + WeaponSettings.PickupRespawnTicks;
    }

    /// <summary>
    /// A press of the use key on <paramref name="input"/>'s tick, with <paramref name="before"/> the state before
    /// that tick's step: only a new press takes a weapon.
    /// </summary>
    public static bool IsUsePressed(in PlayerState before, in PlayerInput input) =>
        input.Has(InputButtons.Use) && (before.HeldButtons & InputButtons.Use) == 0;

    /// <summary>The weapon's point within <see cref="Reach"/> of the player's hull.</summary>
    public static bool IsInReach(in PlayerState player, in WeaponPickup pickup)
    {
        var point = pickup.Position + new Vector3(0f, FloatHeight, 0f);
        var half = MovementSettings.HullHalfWidth;
        var height = MovementSettings.HullHeightOf(player.Stance);
        var min = player.Position - new Vector3(half, 0f, half);
        var max = player.Position + new Vector3(half, height, half);
        var closest = new Vector3(
            Math.Clamp(point.X, min.X, max.X), Math.Clamp(point.Y, min.Y, max.Y), Math.Clamp(point.Z, min.Z, max.Z));
        return closest.DistanceSquaredTo(point) <= Reach * Reach;
    }
}
