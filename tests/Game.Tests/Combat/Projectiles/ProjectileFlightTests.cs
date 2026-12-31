using Game.Combat;
using Game.Combat.Projectiles;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Physics;
using Game.Simulation;
using Game.Tests.Fakes;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat.Projectiles;

/// <summary>A projectile's straight flight, its catch-up, and what stops it.</summary>
public class ProjectileFlightTests
{
    private const int Owner = 1;
    private const int Other = 2;
    private const long FireTick = 1000;

    private static readonly WeaponStats Rocket = WeaponCatalog.Stats(WeaponId.RocketLauncher1);
    private static readonly Vector3 Eye = new(0f, MovementSettings.EyeHeight, 0f);

    private AnalyticPhysicsWorld _world = null!;

    [SetUp]
    public void SetUp()
    {
        _world = TestMaps.Floor();
    }

    [Test]
    public void TheCatchUpIsHowFarBehindTheOthersWereSeenUpToTheCap()
    {
        var cap = WeaponSettings.ProjectileCatchUpTicks * PlayerInput.ViewDelayStepsPerTick;

        Assert.That(ProjectileFlight.CatchUpSteps(10), Is.EqualTo(10));
        Assert.That(ProjectileFlight.CatchUpSteps(ushort.MaxValue), Is.EqualTo(cap));
    }

    [Test]
    public void LaunchingFliesFromTheEyeAlongTheAimFlownAheadByTheCatchUp()
    {
        var shooter = new PlayerState { EntityId = Owner, Weapon = WeaponId.RocketLauncher1, Position = Vector3.Zero };
        var input = new PlayerInput(FireTick, 0, 0, 0, 0, InputButtons.Fire, viewDelay: 64);

        var projectile = ProjectileFlight.Launch(3, 0, shooter, input);

        Assert.That(projectile.Origin.DistanceTo(Aim.Eye(shooter)), Is.LessThan(1e-4f), "snapped");
        Assert.That(projectile.Direction.IsEqualApprox(Aim.Direction(0, 0)), Is.True);
        Assert.That(projectile.LaunchTime, Is.EqualTo(FireTick - 0.25));
        var expected = 0.25f * SimulationRate.TickDt * Rocket.ProjectileSpeed;
        Assert.That(ProjectileFlight.Distance(projectile, FireTick), Is.EqualTo(expected).Within(1e-5f));
    }

    [Test]
    public void ItFliesAtItsSpeedFromItsLaunchTimeAndNotBefore()
    {
        var projectile = Forward();
        var second = SimulationRate.TicksPerSecond;

        Assert.That(ProjectileFlight.Distance(projectile, FireTick - 10), Is.Zero);
        Assert.That(
            ProjectileFlight.Distance(projectile, FireTick + second), Is.EqualTo(Rocket.ProjectileSpeed).Within(1e-3f));
    }

    [Test]
    public void AWallStopsItAndItExplodesThere()
    {
        _world.AddBox(new Vector3(0f, 2f, -10f), new Vector3(5f, 2f, 0.5f));

        var exploded = ProjectileFlight.Step(
            Forward(), FireTick, FireTick + SimulationRate.TicksPerSecond, _world, default, out var target, out var at);

        Assert.That((exploded, target), Is.EqualTo((true, -1)));
        Assert.That(at.Z, Is.EqualTo(-9.5f).Within(1e-3f));
    }

    [Test]
    public void ItHitsTheNearestBodyItPassesCloseByButNeverItsOwner()
    {
        var aside = MovementSettings.HullHalfWidth + Rocket.ProjectileRadius * 0.5f;
        var targets = new[] { Body(Owner, -2f), Body(Other, -6f, aside), Body(Other + 1, -8f) };

        var exploded = ProjectileFlight.Step(
            Forward(), FireTick, FireTick + SimulationRate.TicksPerSecond, _world, targets, out var target, out var at);

        Assert.That((exploded, target), Is.EqualTo((true, 1)));
        Assert.That(at.Z, Is.EqualTo(-6f + MovementSettings.HullHalfWidth + Rocket.ProjectileRadius).Within(1e-3f));
    }

    [Test]
    public void TheDeadAreNotInItsWay()
    {
        var dead = Body(Other, -4f);
        dead.LifeState = LifeState.Dead;

        var exploded = ProjectileFlight.Step(
            Forward(), FireTick, FireTick + SimulationRate.TicksPerSecond, _world, new[] { dead }, out _, out _);

        Assert.That(exploded, Is.False);
    }

    [Test]
    public void WithNothingInTheWayItExplodesInTheAirWhenItsTimeIsUp()
    {
        var projectile = Forward();
        var halfway = FireTick + Rocket.ProjectileLifetimeTicks / 2;
        var past = FireTick + Rocket.ProjectileLifetimeTicks + 10;

        Assert.That(ProjectileFlight.Step(projectile, FireTick, halfway, _world, default, out _, out _), Is.False);
        var exploded = ProjectileFlight.Step(projectile, halfway, past, _world, default, out var target, out var at);
        Assert.That(exploded, Is.True);
        Assert.That(target, Is.EqualTo(-1));
        Assert.That(at.DistanceTo(Eye), Is.EqualTo(ProjectileFlight.MaxDistance(projectile)).Within(1e-2f));
    }

    /// <summary>Fired level along -Z from the eye at the origin, with no catch-up.</summary>
    private static Projectile Forward() => new()
    {
        OwnerEntityId = Owner,
        Weapon = WeaponId.RocketLauncher1,
        Origin = Eye,
        FireTick = FireTick,
    };

    private static PlayerState Body(int entityId, float z, float x = 0f) =>
        new() { EntityId = entityId, Position = new Vector3(x, 0f, z) };
}
