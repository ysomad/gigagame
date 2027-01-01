using Game.Combat;
using Game.Combat.Pickups;
using Game.Combat.Weapons;
using Game.Simulation;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Combat.Pickups;

public class PickupRulesTests
{
    private static readonly WeaponPickup Shotgun = new(new Vector3(3f, 0f, -2f), WeaponId.Shotgun1);

    [Test]
    public void WalkingIntoAWeaponTakesItFull()
    {
        var player = Alive(Shotgun.Position);
        Assert.That(PickupRules.WhyCannotPickUp(player, Shotgun, 0, 10), Is.EqualTo(PickupRefusal.None));

        var back = PickupRules.PickUp(ref player, Shotgun, 10);

        Assert.That(player.Weapon, Is.EqualTo(WeaponId.Shotgun1));
        Assert.That(player.Ammo, Is.EqualTo(WeaponCatalog.Stats(WeaponId.Shotgun1).Magazine));
        Assert.That(back, Is.EqualTo(10 + WeaponSettings.PickupRespawnTicks));
    }

    [Test]
    public void TouchingAWeaponOfAnEmptySlotTakesItInHandFullAndHolstersTheOneHeld()
    {
        var player = Alive(Shotgun.Position);
        Assert.That(PickupRules.TakesOnTouch(player, Shotgun, 0, 10), Is.True, "a pistol in hand, nothing holstered");

        var back = PickupRules.PickUp(ref player, Shotgun, 10);

        Assert.That(player.Weapon, Is.EqualTo(WeaponId.Shotgun1));
        Assert.That(player.Ammo, Is.EqualTo(WeaponCatalog.Stats(WeaponId.Shotgun1).Magazine));
        Assert.That((player.HasHolstered, player.HolsteredWeapon), Is.EqualTo((true, WeaponCatalog.Loadout)));
        Assert.That(back, Is.EqualTo(10 + WeaponSettings.PickupRespawnTicks));
    }

    [Test]
    public void AWeaponOfATakenSlotWaitsForTheUseKey()
    {
        var holding = Alive(Shotgun.Position);
        PlayerCombat.Arm(ref holding, WeaponId.AssaultRifle1);
        var holstered = Alive(Shotgun.Position);
        PlayerCombat.PickUp(ref holstered, WeaponId.SniperRifle1);
        PlayerCombat.PickUp(ref holstered, WeaponId.Revolver1);
        var pistol = new WeaponPickup(Shotgun.Position, WeaponId.Revolver1);

        Assert.That(PickupRules.TakesOnTouch(holding, Shotgun, 0, 1), Is.False, "a primary in hand");
        Assert.That(PickupRules.TakesOnTouch(holstered, Shotgun, 0, 1), Is.False, "a primary holstered");
        Assert.That(PickupRules.TakesOnTouch(holding, pistol, 0, 1), Is.True, "no pistol carried");
        Assert.That(PickupRules.CanPickUp(holding, Shotgun, 0, 1), Is.True, "the use key still takes it");
    }

    [Test]
    public void NothingIsTakenOnTouchWhenItCouldNotBePickedUp()
    {
        var dead = Alive(Shotgun.Position);
        dead.LifeState = LifeState.Dead;
        var player = Alive(Shotgun.Position);

        Assert.That(PickupRules.TakesOnTouch(dead, Shotgun, 0, 1), Is.False);
        Assert.That(PickupRules.TakesOnTouch(player, Shotgun, 50, 49), Is.False, "not back yet");
    }

    [Test]
    public void ATakenWeaponIsBackOnlyAtItsTick()
    {
        var player = Alive(Shotgun.Position);

        Assert.That(PickupRules.WhyCannotPickUp(player, Shotgun, 50, 49), Is.EqualTo(PickupRefusal.NotReady));
        Assert.That(PickupRules.CanPickUp(player, Shotgun, 50, 50), Is.True);
    }

    [Test]
    public void TheDeadAndTheFarCannotTakeIt()
    {
        var dead = Alive(Shotgun.Position);
        dead.LifeState = LifeState.Dead;
        var far = Alive(Shotgun.Position + new Vector3(2f, 0f, 0f));
        var above = Alive(Shotgun.Position + new Vector3(0f, 3f, 0f));

        Assert.That(PickupRules.WhyCannotPickUp(dead, Shotgun, 0, 1), Is.EqualTo(PickupRefusal.Dead));
        Assert.That(PickupRules.WhyCannotPickUp(far, Shotgun, 0, 1), Is.EqualTo(PickupRefusal.OutOfReach));
        Assert.That(PickupRules.WhyCannotPickUp(above, Shotgun, 0, 1), Is.EqualTo(PickupRefusal.OutOfReach));
    }

    [Test]
    public void BrushingPastWithTheHullIsEnough()
    {
        var beside = Alive(Shotgun.Position + new Vector3(0.6f, 0f, 0f));
        Assert.That(PickupRules.CanPickUp(beside, Shotgun, 0, 1), Is.True);
    }

    private static PlayerState Alive(Vector3 feet) => new()
    {
        Position = feet,
        LifeState = LifeState.Alive,
        Health = WeaponSettings.MaxHealth,
        Weapon = WeaponCatalog.Loadout,
    };
}
