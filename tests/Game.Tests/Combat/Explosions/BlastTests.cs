using Game.Combat.Explosions;
using Game.Physics;
using Game.Simulation;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Combat.Explosions;

/// <summary>What an explosion does around it: reach, falloff, walls and the push.</summary>
public class BlastTests
{
    private const float Radius = 4f;

    private static readonly PlayerState Target = new() { Position = new Vector3(0f, 0f, -5f) };

    [TestCase(0f, 1f)]
    [TestCase(2f, 0.5f)]
    [TestCase(4f, 0f)]
    [TestCase(6f, 0f)]
    public void TheForceFallsOffInAStraightLineToTheRadius(float away, float expected)
    {
        var center = Blast.Point(Target) + new Vector3(away, 0f, 0f);

        Assert.That(Blast.Falloff(center, Radius, Target), Is.EqualTo(expected).Within(1e-5f));
        Assert.That(Blast.IsInRadius(center, Radius, Target), Is.EqualTo(away <= Radius));
    }

    [Test]
    public void AWallBetweenShieldsTheTarget()
    {
        var world = TestMaps.Floor();
        var center = Blast.Point(Target) + new Vector3(0f, 0f, 3f);
        Assert.That(Blast.IsShielded(world, center, Target), Is.False);

        world.AddBox(new Vector3(0f, 1f, -3.5f), new Vector3(2f, 1f, 0.1f));
        Assert.That(Blast.IsShielded(world, center, Target), Is.True);
    }

    [Test]
    public void ThePushIsAwayFromTheMiddleAndStraightUpFromRightOnTop()
    {
        var below = Blast.Point(Target) - new Vector3(0f, 1f, 0f);
        var beside = Blast.Point(Target) + new Vector3(1f, 0f, 0f);

        Assert.That(Blast.Knockback(below, Target, 10f).IsEqualApprox(new Vector3(0f, 10f, 0f)), Is.True);
        Assert.That(Blast.Knockback(beside, Target, 10f).IsEqualApprox(new Vector3(-10f, 0f, 0f)), Is.True);
        Assert.That(Blast.Knockback(Blast.Point(Target), Target, 3f), Is.EqualTo(new Vector3(0f, 3f, 0f)));
    }

    [Test]
    public void TheLivingTakeThePushOnTopOfTheirSpeedAndTheDeadDoNotMove()
    {
        var living = Target;
        living.Velocity = new Vector3(1f, 0f, 0f);
        var dead = living;
        dead.LifeState = LifeState.Dead;

        Blast.Push(ref living, new Vector3(0f, 5f, 0f));
        Blast.Push(ref dead, new Vector3(0f, 5f, 0f));

        Assert.That(living.Velocity.DistanceTo(new Vector3(1f, 5f, 0f)), Is.LessThan(1e-3f), "snapped");
        Assert.That(dead.Velocity, Is.EqualTo(new Vector3(1f, 0f, 0f)));
    }
}
