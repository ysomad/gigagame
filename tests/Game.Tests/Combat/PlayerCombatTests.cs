using Game.Combat;
using Game.Combat.Weapons;
using Game.Simulation;

using System;

using NUnit.Framework;

namespace Game.Tests.Combat;

public class PlayerCombatTests
{
    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);
    private const InputButtons Fire = InputButtons.Fire;

    [Test]
    public void PistolFiresOncePerPress()
    {
        var state = Armed();

        var shots = 0;
        for (long tick = 1; tick <= 100; tick++)
        {
            shots += Step(ref state, tick, Fire) == AttackKind.Shot ? 1 : 0;
        }

        Assert.That(shots, Is.EqualTo(1));
        Assert.That(state.Ammo, Is.EqualTo(Pistol.Magazine - 1));
    }

    [Test]
    public void FireRateHoldsAgainstPressesEveryOtherTick()
    {
        var state = Armed();
        var shots = 0;
        var ticks = Pistol.ShotTicks * 4;
        for (long tick = 1; tick <= ticks; tick++)
        {
            var buttons = tick % 2 == 1 ? Fire : InputButtons.None;
            shots += Step(ref state, tick, buttons) == AttackKind.Shot ? 1 : 0;
        }

        Assert.That(shots, Is.EqualTo(4));
    }

    [Test]
    public void EmptyMagazineRefusesAndAPressReloadsInTime()
    {
        var state = Armed();
        state.Ammo = 0;
        Assert.That(PlayerCombat.WhyCannotFire(state, 1), Is.EqualTo(FireRefusal.Empty));

        Assert.That(Step(ref state, 1, Fire), Is.EqualTo(AttackKind.None));
        Assert.That(state.IsReloading, Is.True);
        Assert.That(PlayerCombat.WhyCannotFire(state, 2), Is.EqualTo(FireRefusal.Reloading));

        var done = 1 + Pistol.ReloadTicks;
        Step(ref state, done - 1, InputButtons.None);
        Assert.That(state.Ammo, Is.Zero, "one tick early");
        Step(ref state, done, InputButtons.None);
        Assert.That(state.Ammo, Is.EqualTo(Pistol.Magazine));
        Assert.That(Step(ref state, done + 1, Fire), Is.EqualTo(AttackKind.Shot));
    }

    [Test]
    public void ReloadProgressRunsFromStartToFull()
    {
        var state = Armed();
        state.Ammo = 0;
        Assert.That(PlayerCombat.ReloadProgress(state, 1), Is.Zero, "not reloading");

        Step(ref state, 1, InputButtons.Reload);
        var end = 1 + Pistol.ReloadTicks;
        Assert.That(PlayerCombat.ReloadProgress(state, 1), Is.Zero);
        Assert.That(PlayerCombat.ReloadProgress(state, 1 + Pistol.ReloadTicks / 2.0), Is.EqualTo(0.5f));
        Assert.That(PlayerCombat.ReloadProgress(state, end), Is.EqualTo(1f));
        Assert.That(PlayerCombat.ReloadProgress(state, end + 10), Is.EqualTo(1f), "clamped");
    }

    [Test]
    public void ReloadIsRefusedWhenFull()
    {
        var state = Armed();

        Assert.That(PlayerCombat.WhyCannotReload(state, 1), Is.EqualTo(ReloadRefusal.Full));
        Step(ref state, 1, InputButtons.Reload);
        Assert.That(state.IsReloading, Is.False);
    }

    [Test]
    public void TheDeadDoNothing()
    {
        var state = Armed();
        state.LifeState = LifeState.Dead;

        Assert.That(PlayerCombat.WhyCannotFire(state, 1), Is.EqualTo(FireRefusal.Dead));
        Assert.That(PlayerCombat.WhyCannotReload(state, 1), Is.EqualTo(ReloadRefusal.Dead));
        Assert.That(Step(ref state, 1, Fire), Is.EqualTo(AttackKind.None));
    }

    [Test]
    public void PassedTimersAreCleared()
    {
        var state = Armed();
        Step(ref state, 1, Fire);
        Assert.That(state.NextAttackTick, Is.EqualTo(1 + Pistol.ShotTicks));

        Step(ref state, 1 + Pistol.ShotTicks, InputButtons.None);

        Assert.That(state.NextAttackTick, Is.Zero);
    }

    [TestCase(Stance.Standing)]
    [TestCase(Stance.Crouching)]
    [TestCase(Stance.Sliding)]
    [TestCase(Stance.Crawling)]
    public void ScopeHoldsInEveryStanceAndFiresScoped(Stance stance)
    {
        var state = Armed();
        state.Stance = stance;

        Step(ref state, 1, InputButtons.Scope);
        Assert.That(state.Scoped, Is.True);
        Assert.That(Step(ref state, 2, InputButtons.Scope | Fire), Is.EqualTo(AttackKind.Shot));
        Assert.That(state.Scoped, Is.True);

        Step(ref state, 3, InputButtons.None);
        Assert.That(state.Scoped, Is.False, "released");
    }

    [Test]
    public void ReloadLowersTheSightsUntilDone()
    {
        var state = Armed();
        state.Ammo = 1;
        Step(ref state, 1, InputButtons.Scope);

        Step(ref state, 2, InputButtons.Scope | InputButtons.Reload);
        Assert.That(PlayerCombat.WhyCannotScope(state), Is.EqualTo(ScopeRefusal.Reloading));
        Assert.That(state.Scoped, Is.False);

        var done = 2 + Pistol.ReloadTicks;
        Step(ref state, done, InputButtons.Scope);
        Assert.That(state.Scoped, Is.True, "still held after the reload");
    }

    [Test]
    public void TheDeadCannotScope()
    {
        var state = Armed();
        Step(ref state, 1, InputButtons.Scope);
        state.LifeState = LifeState.Dead;

        Assert.That(PlayerCombat.WhyCannotScope(state), Is.EqualTo(ScopeRefusal.Dead));
        Step(ref state, 2, InputButtons.Scope);
        Assert.That(state.Scoped, Is.False);
    }

    [Test]
    public void AutomaticWeaponFiresWhileHeldAtItsRate()
    {
        var rifle = WeaponCatalog.Stats(WeaponId.AssaultRifle1);
        Assert.That(rifle.Automatic, Is.True);
        var state = Armed();
        PlayerCombat.Arm(ref state, WeaponId.AssaultRifle1);

        var shots = 0;
        var ticks = rifle.ShotTicks * 5;
        for (long tick = 1; tick <= ticks; tick++)
        {
            shots += Step(ref state, tick, Fire) == AttackKind.Shot ? 1 : 0;
        }

        Assert.That(shots, Is.EqualTo(5));
        Assert.That(state.Ammo, Is.EqualTo(rifle.Magazine - 5));
    }

    [Test]
    public void HoldingAnEmptyAutomaticWeaponDoesNotReloadUntilPressed()
    {
        var state = Armed();
        PlayerCombat.Arm(ref state, WeaponId.Bullpup1);
        state.Ammo = 0;
        state.HeldButtons = Fire;

        Step(ref state, 1, Fire);
        Assert.That(state.IsReloading, Is.False);
        Step(ref state, 2, InputButtons.None);
        Step(ref state, 3, Fire);
        Assert.That(state.IsReloading, Is.True);
    }

    [Test]
    public void ArmingFillsTheMagazineAndStopsAReload()
    {
        var state = Armed();
        state.Ammo = 0;
        Step(ref state, 1, Fire);
        Assert.That(state.IsReloading, Is.True);

        PlayerCombat.Arm(ref state, WeaponId.Shotgun1);

        Assert.That(state.Weapon, Is.EqualTo(WeaponId.Shotgun1));
        Assert.That(state.Ammo, Is.EqualTo(WeaponCatalog.Stats(WeaponId.Shotgun1).Magazine));
        Assert.That(state.IsReloading, Is.False);
        Assert.That(PlayerCombat.CanReload(state, 2), Is.False);
    }

    [Test]
    public void APrimaryPickedUpGoesInHandAndThePistolToTheHolster()
    {
        var state = Armed();
        state.Ammo = 3;

        PlayerCombat.PickUp(ref state, WeaponId.AssaultRifle1);

        Assert.That(state.Weapon, Is.EqualTo(WeaponId.AssaultRifle1));
        Assert.That(state.Ammo, Is.EqualTo(WeaponCatalog.Stats(WeaponId.AssaultRifle1).Magazine));
        Assert.That(state.HasHolstered, Is.True);
        Assert.That((state.HolsteredWeapon, state.HolsteredAmmo), Is.EqualTo((WeaponId.Pistol1, 3)));
    }

    [Test]
    public void AWeaponOfTheSlotInHandReplacesIt()
    {
        var state = Armed();
        PlayerCombat.PickUp(ref state, WeaponId.AssaultRifle1);

        PlayerCombat.PickUp(ref state, WeaponId.SniperRifle1);

        Assert.That(state.Weapon, Is.EqualTo(WeaponId.SniperRifle1));
        Assert.That(state.HolsteredWeapon, Is.EqualTo(WeaponId.Pistol1), "the pistol stays");
    }

    [Test]
    public void AWeaponOfTheHolsteredSlotReplacesTheHolsteredOne()
    {
        var state = Armed();
        PlayerCombat.PickUp(ref state, WeaponId.AssaultRifle1);
        Step(ref state, 1, InputButtons.SecondarySlot);
        Assert.That(state.Weapon, Is.EqualTo(WeaponId.Pistol1));

        PlayerCombat.PickUp(ref state, WeaponId.Shotgun1);

        Assert.That(state.Weapon, Is.EqualTo(WeaponId.Shotgun1));
        Assert.That(state.HolsteredWeapon, Is.EqualTo(WeaponId.Pistol1), "the rifle is gone, the pistol holstered");
    }

    [Test]
    public void ASlotKeySwapsKeepingAmmoAndTheDrawDelaysTheFirstShot()
    {
        var state = Armed();
        PlayerCombat.PickUp(ref state, WeaponId.AssaultRifle1);
        state.HolsteredAmmo = 4;
        state.Ammo = 9;

        Step(ref state, 10, InputButtons.SecondarySlot);

        Assert.That((state.Weapon, state.Ammo), Is.EqualTo((WeaponId.Pistol1, 4)));
        Assert.That((state.HolsteredWeapon, state.HolsteredAmmo), Is.EqualTo((WeaponId.AssaultRifle1, 9)));
        var drawn = 10 + Pistol.DrawTicks;
        Assert.That(PlayerCombat.WhyCannotFire(state, drawn - 1), Is.EqualTo(FireRefusal.Cooldown));
        Step(ref state, 11, InputButtons.None);
        Assert.That(Step(ref state, drawn, Fire), Is.EqualTo(AttackKind.Shot));
    }

    [Test]
    public void SwitchingNeedsAWeaponInTheOtherSlotAndALife()
    {
        var state = Armed();
        Assert.That(PlayerCombat.WhyCannotSwitch(state, WeaponSlot.Primary), Is.EqualTo(SwitchRefusal.EmptySlot));
        Assert.That(PlayerCombat.WhyCannotSwitch(state, WeaponSlot.Secondary), Is.EqualTo(SwitchRefusal.AlreadyHeld));

        PlayerCombat.PickUp(ref state, WeaponId.Bullpup1);
        state.LifeState = LifeState.Dead;
        Assert.That(PlayerCombat.WhyCannotSwitch(state, WeaponSlot.Secondary), Is.EqualTo(SwitchRefusal.Dead));
    }

    [Test]
    public void SwitchingCancelsAReloadAndLowersTheSights()
    {
        var state = Armed();
        PlayerCombat.PickUp(ref state, WeaponId.AssaultRifle1);
        state.Ammo = 1;
        Step(ref state, 1, InputButtons.Reload);
        Assert.That(state.IsReloading, Is.True);

        Step(ref state, 2, InputButtons.SecondarySlot | InputButtons.Scope);

        Assert.That(state.IsReloading, Is.False);
        Assert.That(state.HolsteredAmmo, Is.EqualTo(1), "the reload did not finish");
    }

    [Test]
    public void ARespawnCarriesThePistolAlone()
    {
        var state = Armed();
        PlayerCombat.PickUp(ref state, WeaponId.SniperRifle1);

        PlayerCombat.Rearm(ref state);

        Assert.That(state.Weapon, Is.EqualTo(WeaponCatalog.Loadout));
        Assert.That(state.HasHolstered, Is.False);
        Assert.That(state, Is.EqualTo(Armed()), "an empty holster compares equal");
    }

    [Test]
    public void TheShotgunSkillGoesOffOnAPressThenWaitsItsCooldown()
    {
        var state = Armed();
        PlayerCombat.PickUp(ref state, WeaponId.Shotgun1);
        var cooldown = WeaponCatalog.Stats(WeaponId.Shotgun1).SkillCooldownTicks;

        Assert.That(Step(ref state, 1, InputButtons.Skill), Is.EqualTo(AttackKind.Skill));
        Assert.That(Step(ref state, 2, InputButtons.Skill), Is.EqualTo(AttackKind.None), "held, not pressed");
        Step(ref state, 3, InputButtons.None);
        Assert.That(PlayerCombat.WhyCannotUseSkill(state, 3), Is.EqualTo(SkillRefusal.Cooldown));
        Assert.That(Step(ref state, 1 + cooldown, InputButtons.Skill), Is.EqualTo(AttackKind.Skill));
    }

    [Test]
    public void AWeaponWithoutASkillIgnoresItsKey()
    {
        var state = Armed();

        Assert.That(PlayerCombat.WhyCannotUseSkill(state, 1), Is.EqualTo(SkillRefusal.NoSkill));
        Assert.That(Step(ref state, 1, InputButtons.Skill), Is.EqualTo(AttackKind.None));
    }

    [Test]
    public void ScopeTicksCountUpToTheScopeInTimeAndResetWhenLowered()
    {
        var state = Armed();
        for (long tick = 1; tick <= Pistol.ScopeInTicks + 5; tick++)
        {
            Step(ref state, tick, InputButtons.Scope);
        }

        Assert.That(state.ScopeTicks, Is.EqualTo(Pistol.ScopeInTicks));
        Step(ref state, 100, InputButtons.None);
        Assert.That(state.ScopeTicks, Is.Zero);
    }

    [Test]
    public void AShotTakesItsSpreadBeforeAddingBloomWhichThenRecovers()
    {
        var state = Armed();
        state.OnGround = true;

        Step(ref state, 1, Fire);

        Assert.That(state.ShotSpread, Is.EqualTo(Pistol.HipSpread), "no bloom yet");
        Assert.That(state.BloomMilliDegrees, Is.EqualTo((int)MathF.Round(Pistol.BloomPerShot * 1000f)));
        for (long tick = 2; tick < 2 + Pistol.BloomRecoveryTicks; tick++)
        {
            Step(ref state, tick, InputButtons.None);
            Assert.That(state.ShotSpread, Is.Zero, "only a shot's tick has a spread");
        }

        Assert.That(state.BloomMilliDegrees, Is.Zero);
    }

    [Test]
    public void BloomStopsAtItsMax()
    {
        var state = Armed();
        PlayerCombat.PickUp(ref state, WeaponId.Bullpup1);
        var bullpup = WeaponCatalog.Stats(WeaponId.Bullpup1);

        // Most of a magazine, stopping on a shot: bloom builds, none of it recovered yet.
        var shots = 0;
        for (long tick = 1; shots < bullpup.Magazine - 1; tick++)
        {
            shots += Step(ref state, tick, Fire) == AttackKind.Shot ? 1 : 0;
        }

        Assert.That(state.BloomMilliDegrees, Is.LessThanOrEqualTo((int)MathF.Round(bullpup.BloomMax * 1000f)));
        Assert.That(state.BloomMilliDegrees, Is.GreaterThan(0));
    }

    [Test]
    public void AStrikeGoesOffOnAPressWithAnyWeaponThenWaitsItsCooldown()
    {
        var state = Armed();
        PlayerCombat.PickUp(ref state, WeaponId.Shotgun1);

        Assert.That(Step(ref state, 1, InputButtons.Strike), Is.EqualTo(AttackKind.Strike));
        Assert.That(Step(ref state, 2, InputButtons.Strike), Is.EqualTo(AttackKind.None), "held, not pressed");
        Step(ref state, 3, InputButtons.None);
        Assert.That(PlayerCombat.WhyCannotStrike(state, 3), Is.EqualTo(StrikeRefusal.Cooldown));
        Assert.That(Step(ref state, 4, InputButtons.Strike), Is.EqualTo(AttackKind.None));
        Step(ref state, 5, InputButtons.None);
        var ready = 1 + WeaponSettings.StrikeCooldownTicks;
        Assert.That(Step(ref state, ready, InputButtons.Strike), Is.EqualTo(AttackKind.Strike));
    }

    [Test]
    public void AStrikeHoldsTheNextShotUntilItsRecovery()
    {
        var state = Armed();
        Step(ref state, 1, InputButtons.Strike);
        var recovered = 1 + WeaponSettings.StrikeRecoveryTicks;

        Assert.That(Step(ref state, 2, InputButtons.Fire), Is.EqualTo(AttackKind.None));
        Assert.That(PlayerCombat.WhyCannotFire(state, recovered - 1), Is.EqualTo(FireRefusal.Cooldown));
        Step(ref state, recovered - 1, InputButtons.None);
        Assert.That(Step(ref state, recovered, InputButtons.Fire), Is.EqualTo(AttackKind.Shot));
    }

    [Test]
    public void AStrikeCutsAReloadAndLowersTheSights()
    {
        var state = Armed();
        state.Ammo = 1;
        Step(ref state, 1, InputButtons.Reload | InputButtons.Scope);
        Assert.That(state.IsReloading, Is.True);

        Step(ref state, 2, InputButtons.Strike | InputButtons.Scope);

        Assert.That(state.IsReloading, Is.False);
        Assert.That(state.Scoped, Is.False);
        Assert.That(state.Ammo, Is.EqualTo(1));
    }

    [Test]
    public void TheDeadCannotStrikeAndARespawnClearsTheCooldown()
    {
        var state = Armed();
        Step(ref state, 1, InputButtons.Strike);
        state.LifeState = LifeState.Dead;

        Assert.That(PlayerCombat.WhyCannotStrike(state, 2), Is.EqualTo(StrikeRefusal.Dead));
        Assert.That(Step(ref state, 2, InputButtons.None), Is.EqualTo(AttackKind.None));
        PlayerCombat.Rearm(ref state);
        Assert.That(state.StrikeReadyTick, Is.Zero);
    }

    private static PlayerState Armed()
    {
        var state = new PlayerState { Health = WeaponSettings.MaxHealth };
        PlayerCombat.Rearm(ref state);
        return state;
    }

    /// <summary>One combat tick, then the held buttons as the movement step leaves them.</summary>
    private static AttackKind Step(ref PlayerState state, long tick, InputButtons buttons)
    {
        var input = new PlayerInput(tick, 0, 0, 0, 0, buttons);
        var attack = PlayerCombat.Step(ref state, input);
        state.HeldButtons = buttons;
        return attack;
    }
}
