using Game.Combat.Weapons;
using Game.Simulation;

using System;

namespace Game.Combat;

/// <summary>
/// The weapon in hand, one tick at a time: reloading and firing, by its <see cref="WeaponStats"/>. Pure, so the
/// client predicts it exactly; whom a shot hits is decided by the server.
/// </summary>
public static class PlayerCombat
{
    /// <summary>Advances the weapon for <paramref name="input"/>'s tick; returns the attack made, if any.</summary>
    public static AttackKind Step(ref PlayerState state, in PlayerInput input)
    {
        var tick = input.Tick;
        var stats = WeaponCatalog.Stats(state.Weapon);
        if (!state.IsAlive)
        {
            state.ReloadEndTick = 0;
            state.NextAttackTick = 0;
            state.Scoped = false;
            return AttackKind.None;
        }

        if (state.IsReloading && tick >= state.ReloadEndTick)
        {
            state.Ammo = stats.Magazine;
            state.ReloadEndTick = 0;
        }

        if (IsPressed(state, input, InputButtons.Reload) && CanReload(state, tick))
        {
            state.ReloadEndTick = tick + stats.ReloadTicks;
        }

        var attack = StepTrigger(ref state, input, stats);
        state.NextAttackTick = state.NextAttackTick <= tick ? 0 : state.NextAttackTick;
        state.Scoped = input.Has(InputButtons.Scope) && CanScope(state);
        return attack;
    }

    /// <summary>Held, not pressed: scoping in any stance, moving or not; a reload lowers the sights.</summary>
    public static ScopeRefusal WhyCannotScope(in PlayerState state)
    {
        if (!state.IsAlive)
        {
            return ScopeRefusal.Dead;
        }

        return state.IsReloading ? ScopeRefusal.Reloading : ScopeRefusal.None;
    }

    public static bool CanScope(in PlayerState state) => WhyCannotScope(state) == ScopeRefusal.None;

    public static FireRefusal WhyCannotFire(in PlayerState state, long tick)
    {
        if (!state.IsAlive)
        {
            return FireRefusal.Dead;
        }

        if (state.IsReloading)
        {
            return FireRefusal.Reloading;
        }

        if (tick < state.NextAttackTick)
        {
            return FireRefusal.Cooldown;
        }

        return state.Ammo <= 0 ? FireRefusal.Empty : FireRefusal.None;
    }

    public static ReloadRefusal WhyCannotReload(in PlayerState state, long tick)
    {
        if (!state.IsAlive)
        {
            return ReloadRefusal.Dead;
        }

        if (state.IsReloading)
        {
            return ReloadRefusal.Reloading;
        }

        if (tick < state.NextAttackTick)
        {
            return ReloadRefusal.Cooldown;
        }

        return state.Ammo >= WeaponCatalog.Stats(state.Weapon).Magazine ? ReloadRefusal.Full : ReloadRefusal.None;
    }

    public static bool CanReload(in PlayerState state, long tick) =>
        WhyCannotReload(state, tick) == ReloadRefusal.None;

    /// <summary>
    /// How far a reload has come at <paramref name="time"/> (in ticks, fractions allowed): 0 as it starts, 1 when
    /// the magazine is full. 0 when not reloading. For drawing only.
    /// </summary>
    public static float ReloadProgress(in PlayerState state, double time)
    {
        if (!state.IsReloading)
        {
            return 0f;
        }

        var reloadTicks = WeaponCatalog.Stats(state.Weapon).ReloadTicks;
        var left = Math.Clamp(state.ReloadEndTick - time, 0.0, reloadTicks);
        return (float)(1.0 - left / reloadTicks);
    }

    /// <summary>A fresh loadout for a fresh life.</summary>
    public static void Rearm(ref PlayerState state)
    {
        state.Weapon = WeaponCatalog.Loadout;
        state.Ammo = WeaponCatalog.Stats(state.Weapon).Magazine;
        state.NextAttackTick = 0;
        state.ReloadEndTick = 0;
        state.Scoped = false;
    }

    /// <summary>Semi-automatic: one shot per press. A press on an empty magazine reloads.</summary>
    private static AttackKind StepTrigger(ref PlayerState state, in PlayerInput input, WeaponStats stats)
    {
        var tick = input.Tick;
        if (!IsPressed(state, input, InputButtons.Fire))
        {
            return AttackKind.None;
        }

        var refusal = WhyCannotFire(state, tick);
        if (refusal == FireRefusal.Empty && CanReload(state, tick))
        {
            state.ReloadEndTick = tick + stats.ReloadTicks;
        }

        if (refusal != FireRefusal.None)
        {
            return AttackKind.None;
        }

        state.Ammo--;
        state.NextAttackTick = tick + stats.ShotTicks;
        return AttackKind.Shot;
    }

    private static bool IsPressed(in PlayerState state, in PlayerInput input, InputButtons button) =>
        input.Has(button) && (state.HeldButtons & button) == 0;
}
