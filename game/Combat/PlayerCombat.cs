using Game.Combat.Hits;
using Game.Combat.Weapons;
using Game.Combat.Weapons.Skills;
using Game.Simulation;

using System;

namespace Game.Combat;

/// <summary>
/// The weapons carried, one tick at a time: switching, reloading, scoping, the skill and firing, by their
/// <see cref="WeaponStats"/>. Pure, so the client predicts it exactly; whom a shot hits is decided by the server.
/// </summary>
public static class PlayerCombat
{
    /// <summary>The longest scope-in time a weapon may have; snapshots send the ticks scoped up to it.</summary>
    public static readonly int MaxScopeInTicks = SimulationRate.ToTicks(1.5);

    /// <summary>The most bloom a weapon may have, as snapshots send it: 15 degrees.</summary>
    public const int MaxBloomMilliDegrees = 15000;

    /// <summary>Advances the weapons for <paramref name="input"/>'s tick; returns the attack made, if any.</summary>
    public static AttackKind Step(ref PlayerState state, in PlayerInput input)
    {
        var tick = input.Tick;
        state.ShotSpread = 0f;
        state.StrikeReadyTick = state.StrikeReadyTick <= tick ? 0 : state.StrikeReadyTick;
        if (!state.IsAlive)
        {
            state.ReloadEndTick = 0;
            state.NextAttackTick = 0;
            state.Scoped = false;
            state.ScopeTicks = 0;
            state.BloomMilliDegrees = 0;
            return AttackKind.None;
        }

        TrySwitch(ref state, input);
        var stats = WeaponCatalog.Stats(state.Weapon);
        if (state.IsReloading && tick >= state.ReloadEndTick)
        {
            state.Ammo = stats.Magazine;
            state.ReloadEndTick = 0;
        }

        if (IsPressed(state, input, InputButtons.Reload) && CanReload(state, tick))
        {
            state.ReloadEndTick = tick + stats.ReloadTicks;
        }

        StepScope(ref state, input, stats);
        RecoverBloom(ref state, stats);
        var struck = IsPressed(state, input, InputButtons.Strike) && CanStrike(state, tick);
        if (struck)
        {
            Strike(ref state, tick);
        }

        var attack = struck ? AttackKind.Strike
            : IsPressed(state, input, InputButtons.Skill) && CanUseSkill(state, tick) ? UseSkill(ref state, tick, stats)
            : StepTrigger(ref state, input, stats);
        state.NextAttackTick = state.NextAttackTick <= tick ? 0 : state.NextAttackTick;
        state.SkillReadyTick = state.SkillReadyTick <= tick ? 0 : state.SkillReadyTick;
        state.HolsteredSkillReadyTick = state.HolsteredSkillReadyTick <= tick ? 0 : state.HolsteredSkillReadyTick;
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

    /// <summary>The skill works between shots too: only its own cooldown and a reload hold it back.</summary>
    public static SkillRefusal WhyCannotUseSkill(in PlayerState state, long tick)
    {
        if (!state.IsAlive)
        {
            return SkillRefusal.Dead;
        }

        if (WeaponCatalog.Of(state.Weapon).Skill == WeaponSkill.None)
        {
            return SkillRefusal.NoSkill;
        }

        if (tick < state.SkillReadyTick)
        {
            return SkillRefusal.Cooldown;
        }

        return state.IsReloading ? SkillRefusal.Reloading : SkillRefusal.None;
    }

    public static bool CanUseSkill(in PlayerState state, long tick) =>
        WhyCannotUseSkill(state, tick) == SkillRefusal.None;

    /// <summary>A strike needs no weapon: only its own cooldown holds it back; it cuts a reload short.</summary>
    public static StrikeRefusal WhyCannotStrike(in PlayerState state, long tick)
    {
        if (!state.IsAlive)
        {
            return StrikeRefusal.Dead;
        }

        return tick < state.StrikeReadyTick ? StrikeRefusal.Cooldown : StrikeRefusal.None;
    }

    public static bool CanStrike(in PlayerState state, long tick) => WhyCannotStrike(state, tick) == StrikeRefusal.None;

    public static SwitchRefusal WhyCannotSwitch(in PlayerState state, WeaponSlot slot)
    {
        if (!state.IsAlive)
        {
            return SwitchRefusal.Dead;
        }

        if (WeaponCatalog.SlotOf(state.Weapon) == slot)
        {
            return SwitchRefusal.AlreadyHeld;
        }

        return state.HasHolstered ? SwitchRefusal.None : SwitchRefusal.EmptySlot;
    }

    public static bool CanSwitch(in PlayerState state, WeaponSlot slot) =>
        WhyCannotSwitch(state, slot) == SwitchRefusal.None;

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

    /// <summary>A fresh loadout for a fresh life: the pistol alone.</summary>
    public static void Rearm(ref PlayerState state)
    {
        state.StrikeReadyTick = 0;
        EmptyHolster(ref state);
        Arm(ref state, WeaponCatalog.Loadout);
    }

    /// <summary><paramref name="weapon"/> in hand, its magazine full, ready to fire.</summary>
    public static void Arm(ref PlayerState state, WeaponId weapon)
    {
        state.Weapon = weapon;
        state.Ammo = WeaponCatalog.Stats(weapon).Magazine;
        state.NextAttackTick = 0;
        state.SkillReadyTick = 0;
        Lower(ref state);
    }

    /// <summary>
    /// A weapon picked up into an empty slot goes to the holster, loaded, and the weapon in hand stays in hand. Only
    /// with the holster empty and <paramref name="weapon"/> of the other slot than the one in hand.
    /// </summary>
    public static void Holster(ref PlayerState state, WeaponId weapon)
    {
        state.HasHolstered = true;
        state.HolsteredWeapon = weapon;
        state.HolsteredAmmo = WeaponCatalog.Stats(weapon).Magazine;
        state.HolsteredSkillReadyTick = 0;
    }

    /// <summary>
    /// A weapon picked up goes in hand, loaded. One of the slot in hand replaces it; one of the other slot sends the
    /// weapon in hand to the holster, and whatever was holstered of the picked slot is gone.
    /// </summary>
    public static void PickUp(ref PlayerState state, WeaponId weapon)
    {
        var slot = WeaponCatalog.SlotOf(weapon);
        if (state.HasHolstered && WeaponCatalog.SlotOf(state.HolsteredWeapon) == slot)
        {
            EmptyHolster(ref state);
        }

        if (WeaponCatalog.SlotOf(state.Weapon) != slot)
        {
            state.HasHolstered = true;
            state.HolsteredWeapon = state.Weapon;
            state.HolsteredAmmo = state.Ammo;
            state.HolsteredSkillReadyTick = state.SkillReadyTick;
        }

        Arm(ref state, weapon);
    }

    /// <summary>The holstered weapon in hand, its magazine as it was left; it fires once drawn.</summary>
    public static void Switch(ref PlayerState state, long tick)
    {
        (state.Weapon, state.HolsteredWeapon) = (state.HolsteredWeapon, state.Weapon);
        (state.Ammo, state.HolsteredAmmo) = (state.HolsteredAmmo, state.Ammo);
        (state.SkillReadyTick, state.HolsteredSkillReadyTick) = (state.HolsteredSkillReadyTick, state.SkillReadyTick);
        var draw = WeaponCatalog.Stats(state.Weapon).DrawTicks;
        state.NextAttackTick = draw > 0 ? tick + draw : 0;
        Lower(ref state);
    }

    /// <summary>Cleared whole, so an empty holster compares equal however it was emptied.</summary>
    private static void EmptyHolster(ref PlayerState state)
    {
        state.HasHolstered = false;
        state.HolsteredWeapon = default;
        state.HolsteredAmmo = 0;
        state.HolsteredSkillReadyTick = 0;
    }

    /// <summary>A slot key pressed: that slot's weapon in hand, if carried and not held already.</summary>
    private static void TrySwitch(ref PlayerState state, in PlayerInput input)
    {
        var wanted = IsPressed(state, input, InputButtons.PrimarySlot) ? WeaponSlot.Primary
            : IsPressed(state, input, InputButtons.SecondarySlot) ? WeaponSlot.Secondary
            : (WeaponSlot?)null;
        if (wanted is { } slot && CanSwitch(state, slot))
        {
            Switch(ref state, input.Tick);
        }
    }

    /// <summary>No reload, sights down, steady again: a weapon just taken in hand.</summary>
    private static void Lower(ref PlayerState state)
    {
        state.ReloadEndTick = 0;
        state.Scoped = false;
        state.ScopeTicks = 0;
        state.BloomMilliDegrees = 0;
    }

    /// <summary>Before the trigger, so a shot the tick the sights go up is still a hip shot in spread.</summary>
    private static void StepScope(ref PlayerState state, in PlayerInput input, WeaponStats stats)
    {
        state.Scoped = input.Has(InputButtons.Scope) && CanScope(state);
        var full = Math.Min(stats.ScopeInTicks, MaxScopeInTicks);
        state.ScopeTicks = state.Scoped ? Math.Min(state.ScopeTicks + 1, full) : 0;
    }

    private static void RecoverBloom(ref PlayerState state, WeaponStats stats)
    {
        if (state.BloomMilliDegrees <= 0)
        {
            return;
        }

        var perTick = Math.Max(1, MilliDegrees(stats.BloomMax) / Math.Max(1, stats.BloomRecoveryTicks));
        state.BloomMilliDegrees = Math.Max(0, state.BloomMilliDegrees - perTick);
    }

    /// <summary>The cooldown starts, the reload stops, the sights drop, and no shot comes until it is over.</summary>
    private static void Strike(ref PlayerState state, long tick)
    {
        state.StrikeReadyTick = tick + WeaponSettings.StrikeCooldownTicks;
        state.ReloadEndTick = 0;
        state.Scoped = false;
        state.ScopeTicks = 0;
        state.NextAttackTick = Math.Max(state.NextAttackTick, tick + WeaponSettings.StrikeRecoveryTicks);
    }

    private static AttackKind UseSkill(ref PlayerState state, long tick, WeaponStats stats)
    {
        state.SkillReadyTick = stats.SkillCooldownTicks > 0 ? tick + stats.SkillCooldownTicks : 0;
        return AttackKind.Skill;
    }

    /// <summary>
    /// Semi-automatic: one shot per press; automatic: shots while held. A press on an empty magazine reloads.
    /// The shot's spread is taken before it adds its own bloom.
    /// </summary>
    private static AttackKind StepTrigger(ref PlayerState state, in PlayerInput input, WeaponStats stats)
    {
        var tick = input.Tick;
        var pulled = stats.Automatic ? input.Has(InputButtons.Fire) : IsPressed(state, input, InputButtons.Fire);
        if (!pulled)
        {
            return AttackKind.None;
        }

        var refusal = WhyCannotFire(state, tick);
        var pressed = IsPressed(state, input, InputButtons.Fire);
        if (refusal == FireRefusal.Empty && pressed && CanReload(state, tick))
        {
            state.ReloadEndTick = tick + stats.ReloadTicks;
        }

        if (refusal != FireRefusal.None)
        {
            return AttackKind.None;
        }

        state.Ammo--;
        state.NextAttackTick = tick + stats.ShotTicks;
        state.ShotSpread = ShotSpread.Degrees(state, stats);
        var bloomMax = Math.Min(MilliDegrees(stats.BloomMax), MaxBloomMilliDegrees);
        state.BloomMilliDegrees = Math.Min(state.BloomMilliDegrees + MilliDegrees(stats.BloomPerShot), bloomMax);
        return AttackKind.Shot;
    }

    private static int MilliDegrees(float degrees) => (int)MathF.Round(degrees * 1000f);

    private static bool IsPressed(in PlayerState state, in PlayerInput input, InputButtons button) =>
        input.Has(button) && (state.HeldButtons & button) == 0;
}
