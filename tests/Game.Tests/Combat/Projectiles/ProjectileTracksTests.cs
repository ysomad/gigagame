using System;

using Game.Combat.Projectiles;
using Game.Combat.Weapons;
using Game.Physics;
using Game.Simulation;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Combat.Projectiles;

/// <summary>What a client draws of projectiles, own and others', and when their blasts are due.</summary>
public class ProjectileTracksTests
{
    private const int Own = 1;
    private const int Other = 2;
    private const long FireTick = 1000;

    private static readonly float Speed = WeaponCatalog.Stats(WeaponId.RocketLauncher1).ProjectileSpeed;
    private static readonly Vector3 Eye = new(0f, 1.6f, 0f);

    private readonly ProjectileBlast[] _blasts = new ProjectileBlast[ProjectileTracks.Capacity];
    private AnalyticPhysicsWorld _world = null!;
    private ProjectileTracks _tracks = null!;

    [SetUp]
    public void SetUp()
    {
        _world = TestMaps.Floor();
        _tracks = new ProjectileTracks();
    }

    [Test]
    public void TheOwnShotShowsAtOnceAndTheServersLaunchTakesItsPlace()
    {
        var index = _tracks.AddOwn(Fired(Own, id: 0), _world);
        Assert.That(_tracks.TryGetPosition(index, TicksAfter(0.1), out _), Is.True);

        _tracks.Apply(Launched(Fired(Own, id: 7)), Own, _world);

        Assert.That(ActiveCount(), Is.EqualTo(1), "the same track, not a second");
        Assert.That(_tracks.ProjectileAt(index).Id, Is.EqualTo(7));
        _tracks.Apply(Ended(ProjectileEventKind.Exploded, 7, 2f), Own, _world);
        Assert.That(_tracks.Advance(TicksAfter(1.0), _blasts), Is.EqualTo(1));
    }

    [Test]
    public void TheBlastIsDueWhenTheProjectileGetsToWhereItExploded()
    {
        _tracks.Apply(Launched(Fired(Other, id: 3)), Own, _world);
        _tracks.Apply(Ended(ProjectileEventKind.Exploded, 3, 10f), Own, _world);

        Assert.That(_tracks.Advance(TicksAfter(5f / Speed), _blasts), Is.Zero, "halfway there");
        Assert.That(_tracks.TryGetPosition(0, TicksAfter(5f / Speed), out var halfway), Is.True);
        Assert.That(halfway.Z, Is.EqualTo(-5f).Within(1e-3f));

        Assert.That(_tracks.Advance(TicksAfter(11f / Speed), _blasts), Is.EqualTo(1));
        Assert.That(_blasts[0].Position.Z, Is.EqualTo(-10f).Within(1e-3f));
        Assert.That(_blasts[0].Weapon, Is.EqualTo(WeaponId.RocketLauncher1));
        Assert.That(ActiveCount(), Is.Zero);
    }

    [Test]
    public void AVanishedProjectileEndsWithoutABlast()
    {
        _tracks.Apply(Launched(Fired(Other, id: 3)), Own, _world);
        _tracks.Apply(Ended(ProjectileEventKind.Vanished, 3, 1f), Own, _world);

        Assert.That(_tracks.Advance(TicksAfter(1.0), _blasts), Is.Zero);
        Assert.That(ActiveCount(), Is.Zero);
    }

    [Test]
    public void AnOwnShotTheServerNeverLaunchedIsDropped()
    {
        _tracks.AddOwn(Fired(Own, id: 0), _world);

        _tracks.Advance(TicksAfter(0.5), _blasts);
        Assert.That(ActiveCount(), Is.EqualTo(1));
        _tracks.Advance(TicksAfter(1.5), _blasts);
        Assert.That(ActiveCount(), Is.Zero);
    }

    [Test]
    public void StoppedByTheMapItHidesThereUntilTheServerSaysItExploded()
    {
        _world.AddBox(new Vector3(0f, 2f, -10f), new Vector3(5f, 2f, 0.5f));
        _tracks.Apply(Launched(Fired(Other, id: 3)), Own, _world);

        Assert.That(_tracks.TryGetPosition(0, TicksAfter(9f / Speed), out _), Is.True);
        Assert.That(_tracks.TryGetPosition(0, TicksAfter(12f / Speed), out var held), Is.False);
        Assert.That(held.Z, Is.EqualTo(-9.5f).Within(1e-3f), "held at the wall");
        Assert.That(ActiveCount(), Is.EqualTo(1), "still waiting");
    }

    [Test]
    public void NothingShowsBeforeItsLaunchTime()
    {
        _tracks.Apply(Launched(Fired(Other, id: 3)), Own, _world);

        Assert.That(_tracks.TryGetPosition(0, FireTick - 5, out _), Is.False);
    }

    private static double TicksAfter(double seconds) => FireTick + seconds * SimulationRate.TicksPerSecond;

    /// <summary>Fired level along -Z from the eye at the origin, with no catch-up.</summary>
    private static Projectile Fired(int owner, byte id) => new()
    {
        Id = id,
        OwnerEntityId = owner,
        Weapon = WeaponId.RocketLauncher1,
        Origin = Eye,
        FireTick = FireTick,
    };

    private static ProjectileEvent Launched(in Projectile projectile) =>
        new(ProjectileEventKind.Launched, projectile, projectile.Origin);

    private static ProjectileEvent Ended(ProjectileEventKind kind, byte id, float distance) =>
        new(kind, new Projectile { Id = id }, Eye + new Vector3(0f, 0f, -distance));

    private int ActiveCount()
    {
        var count = 0;
        for (var i = 0; i < ProjectileTracks.Capacity; i++)
        {
            count += _tracks.IsActive(i) ? 1 : 0;
        }

        return count;
    }
}
