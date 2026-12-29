using Game.Combat.Explosions;
using Game.Combat.Weapons;
using Game.Simulation;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat.Explosions;

public class GunExplosionTests
{
    private static readonly WeaponStats Shotgun = WeaponCatalog.Stats(WeaponId.Shotgun1);

    [Test]
    public void OnlyTheShotgunCanBlowUp()
    {
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            Assert.That(GunExplosion.CanExplode(weapon.Id), Is.EqualTo(weapon.Id == WeaponId.Shotgun1), $"{weapon.Id}");
        }
    }

    [Test]
    public void TheFirstShotsAfterAPickupAreSafe()
    {
        for (var shot = 1; shot <= Shotgun.MishapSafeShots; shot++)
        {
            Assert.That(GunExplosion.MayExplode(Shotgun, shot), Is.False, $"shot {shot}");
            Assert.That(GunExplosion.Explodes(Shotgun, shot, 0f), Is.False, $"shot {shot}, luckiest draw");
        }

        Assert.That(Shotgun.MishapSafeShots, Is.EqualTo(2));
        Assert.That(GunExplosion.MayExplode(Shotgun, Shotgun.MishapSafeShots + 1), Is.True);
    }

    [Test]
    public void LaterShotsExplodeAtTheChance()
    {
        var shot = Shotgun.MishapSafeShots + 1;

        Assert.That(GunExplosion.Explodes(Shotgun, shot, Shotgun.MishapChance - 0.01f), Is.True);
        Assert.That(GunExplosion.Explodes(Shotgun, shot, Shotgun.MishapChance), Is.False);
        Assert.That(GunExplosion.MayExplode(WeaponCatalog.Stats(WeaponId.Pistol1), 100), Is.False);
    }

    [Test]
    public void PiecesFlyTheSameWayForTheSameLifeAndOtherwiseForAnother()
    {
        var piece = GunExplosion.FragmentDirection(7, 42, 3, 5);

        Assert.That(GunExplosion.FragmentDirection(7, 42, 3, 5), Is.EqualTo(piece));
        Assert.That(GunExplosion.FragmentDirection(7, 42, 4, 5), Is.Not.EqualTo(piece), "next life");
        Assert.That(GunExplosion.FragmentDirection(7, 43, 3, 5), Is.Not.EqualTo(piece), "another player");
        Assert.That(GunExplosion.FragmentDirection(8, 42, 3, 5), Is.Not.EqualTo(piece), "another match");
        Assert.That(GunExplosion.FragmentDirection(7, 42, 3, 6), Is.Not.EqualTo(piece), "another piece");
    }

    [Test]
    public void PiecesAreUnitLengthAndSpreadAllAround()
    {
        var sum = Vector3.Zero;
        const int count = 2000;
        for (var i = 0; i < count; i++)
        {
            var direction = GunExplosion.FragmentDirection(7, 42, 3, i);
            Assert.That(direction.Length(), Is.EqualTo(1f).Within(1e-5f));
            sum += direction;
        }

        Assert.That((sum / count).Length(), Is.LessThan(0.08f), "no side favored");
    }

    [Test]
    public void TheGunGoesOffAheadOfTheEye()
    {
        var eye = new Vector3(1f, 1.6f, 2f);
        var aim = Game.Combat.Aim.Direction(0, 0);
        var origin = GunExplosion.Origin(eye, aim);

        Assert.That((origin - eye).Dot(aim), Is.GreaterThan(0.2f));
        Assert.That(origin.Y, Is.LessThan(eye.Y));
        Assert.That(MathF.Abs(origin.DistanceTo(eye)), Is.LessThan(1f));
    }

    [TestCase(0f, true)]
    [TestCase(2.9f, true)]
    [TestCase(3.1f, false)]
    [TestCase(5f, false)]
    public void TheBlastReachesOnlyItsRadius(float away, bool reached)
    {
        var target = new PlayerState { Position = new Vector3(away, 0f, 0f) };
        var origin = GunExplosion.BlastPoint(target) - new Vector3(away, 0f, 0f);

        Assert.That(Shotgun.BlastRadius, Is.EqualTo(3f));
        Assert.That(GunExplosion.IsInBlast(Shotgun, origin, target), Is.EqualTo(reached));
    }

    [Test]
    public void OnlyGunsThatBlowUpHaveABlast()
    {
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            Assert.That(weapon.Stats.BlastRadius > 0f, Is.EqualTo(GunExplosion.CanExplode(weapon.Id)), $"{weapon.Id}");
        }
    }

    [Test]
    public void NoGunThrowsMorePiecesThanAreDrawn()
    {
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            Assert.That(weapon.Stats.FragmentCount, Is.LessThanOrEqualTo(GunExplosion.MaxFragments), $"{weapon.Id}");
        }
    }
}
