using System;

using Game.Combat.Hits;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Combat.Hits;

public class ShotSpreadTests
{
    private static readonly WeaponStats Sniper = WeaponCatalog.Stats(WeaponId.SniperRifle1);

    [Test]
    public void ScopedInFullyIsTighterThanFromTheHip()
    {
        var hip = Still();
        var scoped = Still();
        scoped.Scoped = true;
        scoped.ScopeTicks = Sniper.ScopeInTicks;

        Assert.That(ShotSpread.Degrees(hip, Sniper), Is.EqualTo(Sniper.HipSpread));
        Assert.That(ShotSpread.Degrees(scoped, Sniper), Is.EqualTo(Sniper.ScopedSpread));
        Assert.That(Sniper.ScopedSpread, Is.LessThan(Sniper.HipSpread));
    }

    [Test]
    public void TheSpreadNarrowsAsTheSightsComeUp()
    {
        var state = Still();
        state.Scoped = true;
        state.ScopeTicks = Sniper.ScopeInTicks / 2;

        var halfway = ShotSpread.Degrees(state, Sniper);

        Assert.That(halfway, Is.LessThan(Sniper.HipSpread).And.GreaterThan(Sniper.ScopedSpread));
    }

    [Test]
    public void MovingAndJumpingWidenItAndCrouchingNarrowsIt()
    {
        var still = ShotSpread.Degrees(Still(), Sniper);
        var walking = Still();
        walking.Velocity = new Vector3(MovementSettings.WalkSpeed, 0f, 0f);
        var airborne = Still();
        airborne.OnGround = false;
        var crouched = Still();
        crouched.Stance = Stance.Crouching;

        Assert.That(ShotSpread.Degrees(walking, Sniper), Is.EqualTo(still + Sniper.MoveSpread).Within(1e-4f));
        Assert.That(ShotSpread.Degrees(airborne, Sniper), Is.EqualTo(still + Sniper.AirSpread).Within(1e-4f));
        Assert.That(ShotSpread.Degrees(crouched, Sniper), Is.EqualTo(still * Sniper.CrouchSpreadScale).Within(1e-4f));
    }

    [Test]
    public void BloomAddsItsDegrees()
    {
        var state = Still();
        state.BloomMilliDegrees = 1500;

        Assert.That(ShotSpread.Degrees(state, Sniper), Is.EqualTo(Sniper.HipSpread + 1.5f).Within(1e-4f));
    }

    [Test]
    public void NoSpreadKeepsTheAim()
    {
        var aim = new Vector3(0f, 0f, -1f);

        Assert.That(ShotSpread.Direction(aim, 0f, 7, 3, 100), Is.EqualTo(aim));
    }

    [Test]
    public void TheSameShotAlwaysGoesTheSameWayAndAnotherTickElsewhere()
    {
        var aim = new Vector3(0.6f, 0f, -0.8f);

        var first = ShotSpread.Direction(aim, 5f, 7, 3, 100);

        Assert.That(ShotSpread.Direction(aim, 5f, 7, 3, 100), Is.EqualTo(first));
        Assert.That(ShotSpread.Direction(aim, 5f, 7, 3, 101), Is.Not.EqualTo(first));
        Assert.That(ShotSpread.Direction(aim, 5f, 7, 4, 100), Is.Not.EqualTo(first));
    }

    [Test]
    public void ShotsStayInsideTheConeAndFillIt()
    {
        var aim = new Vector3(0f, 0.6f, -0.8f);
        const float degrees = 4f;
        var widest = 0f;
        for (long tick = 0; tick < 2000; tick++)
        {
            var direction = ShotSpread.Direction(aim, degrees, 11, 2, tick);
            var angle = Mathf.RadToDeg(aim.AngleTo(direction));
            Assert.That(direction.IsNormalized(), Is.True);
            Assert.That(angle, Is.LessThanOrEqualTo(degrees + 1e-3f));
            widest = Math.Max(widest, angle);
        }

        Assert.That(widest, Is.GreaterThan(degrees * 0.95f));
    }

    [Test]
    public void EveryWeaponHitsAChestAtTenMetersFromTheHipStandingStill()
    {
        const float chestRadius = 0.2f;
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            var miss = Miss(ShotSpread.Degrees(Still(), weapon.Stats), 10f) - weapon.Stats.BulletRadius;
            Assert.That(miss, Is.LessThanOrEqualTo(chestRadius), weapon.Id.ToString());
        }
    }

    [Test]
    public void EveryWeaponHitsAHeadAtFortyMetersScopedStandingStill()
    {
        const float headRadius = 0.1f;
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            var scoped = Still();
            scoped.Scoped = true;
            scoped.ScopeTicks = weapon.Stats.ScopeInTicks;
            var miss = Miss(ShotSpread.Degrees(scoped, weapon.Stats), 40f);
            Assert.That(miss, Is.LessThanOrEqualTo(headRadius), weapon.Id.ToString());
        }
    }

    [Test]
    public void ScopingNarrowsEveryWeaponsSpreadAtLeastFivefold()
    {
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            var stats = weapon.Stats;
            Assert.That(stats.ScopedSpread * 5f, Is.LessThanOrEqualTo(stats.HipSpread), weapon.Id.ToString());
        }
    }

    /// <summary>How far off the aim a shot strayed by <paramref name="degrees"/> lands that far away.</summary>
    private static float Miss(float degrees, float distance) => MathF.Tan(Mathf.DegToRad(degrees)) * distance;

    private static PlayerState Still() => new() { OnGround = true, Stance = Stance.Standing };
}
