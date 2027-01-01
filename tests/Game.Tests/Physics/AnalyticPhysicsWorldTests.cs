using System;

using Game.Physics;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Physics;

public class AnalyticPhysicsWorldTests
{
    private static readonly ShapeDescription UnitCube = ShapeDescription.Box(Vector3.One * (0.5f));

    [Test]
    public void ShapeCastHitsTheNearFaceAtTheRightFraction()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(5f, 0f, 0f), Vector3.One * (1f));

        var hit = Cast(world, Vector3.Zero, new Vector3(10f, 0f, 0f));

        Assert.That(hit.Fraction, Is.EqualTo(0.35f).Within(1e-6f));
        Assert.That(hit.Normal, Is.EqualTo(-Vector3.Right));
        Assert.That(hit.EntityId, Is.EqualTo(PhysicsHit.WorldEntityId));
    }

    [Test]
    public void ShapeCastPicksTheClosestOfSeveralSolids()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(8f, 0f, 0f), Vector3.One * (1f));
        world.AddBox(new Vector3(4f, 0f, 0f), Vector3.One * (1f));

        Assert.That(Cast(world, Vector3.Zero, new Vector3(10f, 0f, 0f)).Fraction, Is.EqualTo(0.25f).Within(1e-6f));
    }

    [Test]
    public void SlidingAlongATouchedFaceDoesNotHit()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(0f, -1f, 0f), new Vector3(10f, 0.5f, 10f));

        var touching = new Vector3(0f, 0f, 0f);
        var along = new Vector3(3f, 0f, 0f);
        var away = new Vector3(0f, 1f, 0f);
        Assert.That(world.ShapeCast(UnitCube, touching, along, CollisionLayers.World, out _), Is.False);
        Assert.That(world.ShapeCast(UnitCube, touching, away, CollisionLayers.World, out _), Is.False);
    }

    [Test]
    public void MovingIntoATouchedFaceHitsAtZero()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(0f, -1f, 0f), new Vector3(10f, 0.5f, 10f));

        var hit = Cast(world, Vector3.Zero, new Vector3(1f, -1f, 0f));

        Assert.That(hit.Fraction, Is.Zero);
        Assert.That(hit.Normal, Is.EqualTo(Vector3.Up));
    }

    [Test]
    public void StartInsideIsIgnoredSoTheShapeCanLeave()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(Vector3.Zero, Vector3.One * (2f));
        world.AddHalfSpace(Vector3.Up, new Vector3(0f, 10f, 0f));

        var from = new Vector3(0.3f, 2f, 0f);
        Assert.That(world.ShapeCast(UnitCube, from, new Vector3(5f, 0f, 0f), CollisionLayers.World, out _), Is.False);
        Assert.That(world.RayCast(Vector3.Zero, new Vector3(5f, 0f, 0f), CollisionLayers.World, out _), Is.False);
    }

    [Test]
    public void HalfSpaceHitsAtTheRightFractionWithItsNormal()
    {
        var world = new AnalyticPhysicsWorld();
        var normal = (new Vector3(0f, 1f, 1f)).Normalized();
        world.AddHalfSpace(normal, Vector3.Zero);

        var hit = Cast(world, new Vector3(0f, 5f, 0f), new Vector3(0f, -10f, 0f));

        var reach = 0.5f * (MathF.Abs(normal.Y) + MathF.Abs(normal.Z));
        var expected = (5f * normal.Y - reach) / (10f * normal.Y);
        Assert.That(hit.Fraction, Is.EqualTo(expected).Within(1e-5f));
        Assert.That(hit.Normal.DistanceTo(normal), Is.LessThan(1e-6f));
    }

    [Test]
    public void RayCastIsAZeroSizedCast()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(0f, 0f, -5f), Vector3.One * (1f));

        var to = new Vector3(0f, 0f, -10f);
        Assert.That(world.RayCast(Vector3.Zero, to, CollisionLayers.World, out var hit), Is.True);
        Assert.That(hit.Fraction, Is.EqualTo(0.4f).Within(1e-6f));
        Assert.That(hit.Normal, Is.EqualTo(Vector3.Back));
    }

    [Test]
    public void MaskWithoutWorldHitsNothing()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(Vector3.Zero, Vector3.One * (1f));

        Assert.That(world.RayCast(new Vector3(-5f, 0f, 0f), new Vector3(5f, 0f, 0f), 0u, out _), Is.False);
    }

    [Test]
    public void OverlapReportsTheWorld()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(Vector3.Zero, Vector3.One * (1f));

        Assert.That(world.Overlaps(UnitCube, new Vector3(1.2f, 0f, 0f), CollisionLayers.World), Is.True);
        Assert.That(world.Overlaps(UnitCube, new Vector3(3f, 0f, 0f), CollisionLayers.World), Is.False);
    }

    [Test]
    public void QueriesAllocateNothing()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(5f, 0f, 0f), Vector3.One * (1f));
        world.AddHalfSpace(Vector3.Up, new Vector3(0f, -3f, 0f));
        Cast(world, Vector3.Zero, new Vector3(10f, 0f, 0f));

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            world.ShapeCast(UnitCube, Vector3.Zero, new Vector3(10f, -i, 0f), CollisionLayers.World, out _);
            world.RayCast(Vector3.Zero, new Vector3(10f, 0f, i), CollisionLayers.World, out _);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    private static PhysicsHit Cast(AnalyticPhysicsWorld world, Vector3 from, Vector3 motion)
    {
        Assert.That(world.ShapeCast(UnitCube, from, motion, CollisionLayers.World, out var hit), Is.True);
        return hit;
    }
}
