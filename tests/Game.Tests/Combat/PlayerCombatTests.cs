using Game.Combat;
using Game.Combat.Weapons;
using Game.Simulation;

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
