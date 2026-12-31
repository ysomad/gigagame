using Game.Combat.Hits;
using Game.Combat.Spawning;
using Game.Combat.Weapons;
using Game.Simulation;
using Game.Simulation.Poses;

using System;

using Godot;

namespace Game.Combat;

/// <summary>How much an attack hurts, death and respawn.</summary>
public static class DamageRules
{
    /// <summary>
    /// What <paramref name="weapon"/>'s <paramref name="attack"/> does to <paramref name="part"/>; a skill hurts
    /// through what it sets off, not by itself; a strike hurts the same wherever it lands, whatever is in hand; a
    /// blast by how near it went off (<see cref="Explosions.Blast"/>).
    /// </summary>
    public static int Damage(WeaponId weapon, AttackKind attack, BodyPart part) => attack switch
    {
        AttackKind.Shot => WeaponCatalog.Stats(weapon).Damage(part),
        AttackKind.Strike => WeaponSettings.StrikeDamage,
        _ => 0,
    };

    /// <summary>
    /// Takes <paramref name="damage"/>; true if it killed. At death the body falls and the respawn timer starts.
    /// </summary>
    public static bool Apply(ref PlayerState victim, int damage, long tick)
    {
        if (!victim.IsAlive || damage <= 0)
        {
            return false;
        }

        victim.Health -= damage;
        if (victim.Health > 0)
        {
            return false;
        }

        victim.Health = 0;
        victim.LifeState = LifeState.Dead;
        victim.RespawnTick = tick + WeaponSettings.RespawnTicks;
        victim.Velocity = Vector3.Zero;
        victim.ReloadEndTick = 0;
        PlayerAnimation.Die(ref victim);
        return true;
    }

    /// <summary>Gives back <paramref name="amount"/> hit points, up to full; the dead get nothing.</summary>
    public static void Heal(ref PlayerState player, int amount)
    {
        if (!player.IsAlive || amount <= 0)
        {
            return;
        }

        player.Health = Math.Min(player.Health + amount, WeaponSettings.MaxHealth);
    }

    public static bool IsRespawnDue(in PlayerState player, long tick) =>
        !player.IsAlive && tick >= player.RespawnTick;

    /// <summary>
    /// A new life at <paramref name="spawn"/>: full health, the loadout loaded, standing still, getting up.
    /// </summary>
    public static void Respawn(ref PlayerState player, in SpawnPoint spawn)
    {
        player.Position = spawn.Feet;
        player.Velocity = Vector3.Zero;
        player.Yaw = spawn.Yaw;
        player.Stance = Stance.Standing;
        player.SlideReadyTick = 0;
        player.SlideEasyUntilTick = 0;
        player.CrouchOwedUntilTick = 0;
        player.LifeState = LifeState.Alive;
        player.Health = WeaponSettings.MaxHealth;
        player.RespawnTick = 0;
        player.SpawnSerial = (byte)((player.SpawnSerial + 1) % PlayerState.SpawnSerials);
        PlayerCombat.Rearm(ref player);
        PlayerAnimation.Respawn(ref player);
    }
}
