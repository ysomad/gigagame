using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Physics;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Tests.Fakes;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat;

/// <summary>The strike's wide reach: the body's box grown by its radius, not the hitboxes.</summary>
public class StrikeRulesTests
{
    private static readonly Vector3 Eye = new(0f, MovementSettings.EyeHeight, 0f);
    private static readonly Vector3 Forward = Aim.Direction(0, 0);

    private AnalyticPhysicsWorld _world = null!;

    [SetUp]
    public void SetUp()
    {
        _world = TestMaps.Floor();
    }

    [Test]
    public void ABlowBesideTheBodyStillLands()
    {
        var aside = MovementSettings.HullHalfWidth + WeaponSettings.StrikeRadius * 0.8f;
        var targets = new[] { Target(-1f, aside) };

        Assert.That(StrikeRules.FindTarget(Eye, Forward, _world, targets, out var end), Is.Zero);
        Assert.That(end.Z, Is.EqualTo(-1f).Within(1e-4f), "lands on the body");
    }

    [Test]
    public void ABlowTooFarAsideOrBeyondReachMisses()
    {
        var aside = MovementSettings.HullHalfWidth + WeaponSettings.StrikeRadius * 1.2f;
        var reach = WeaponSettings.StrikeRange + MovementSettings.HullHalfWidth + WeaponSettings.StrikeRadius;
        var beyond = -(reach + 0.1f);
        var targets = new[] { Target(-1f, aside), Target(beyond) };

        Assert.That(StrikeRules.FindTarget(Eye, Forward, _world, targets, out _), Is.EqualTo(-1));
    }

    [Test]
    public void ACrouchingBodyIsReachedLookingOnlyALittleDown()
    {
        var target = Target(-1f);
        target.Stance = Stance.Crouching;
        var overTheHead = Aim.Direction(0, PitchAngle.FromRadians(-0.45f));

        Assert.That(StrikeRules.FindTarget(Eye, overTheHead, _world, new[] { target }, out _), Is.Zero);
    }

    [Test]
    public void TheNearestBodyTakesTheBlowAndAWallStopsIt()
    {
        var targets = new[] { Target(-1.4f), Target(-0.8f) };
        Assert.That(StrikeRules.FindTarget(Eye, Forward, _world, targets, out _), Is.EqualTo(1));

        _world.AddBox(new Vector3(0f, 1f, -0.5f), new Vector3(2f, 1f, 0.05f));
        Assert.That(StrikeRules.FindTarget(Eye, Forward, _world, targets, out _), Is.EqualTo(-1));
    }

    [Test]
    public void TheKnockbackPushesAlongTheGroundAndUpWhereverTheAimPoints()
    {
        var down = Aim.Direction(0, PitchAngle.FromRadians(-1.2f));
        var push = StrikeRules.Knockback(down);

        Assert.That(new Vector2(push.X, push.Z).Length(), Is.EqualTo(WeaponSettings.StrikeKnockback).Within(1e-4f));
        Assert.That(push.Y, Is.EqualTo(WeaponSettings.StrikeLift).Within(1e-4f));
        Assert.That(StrikeRules.Knockback(Vector3.Down), Is.EqualTo(Vector3.Up * WeaponSettings.StrikeLift));
    }

    private static PlayerState Target(float z, float x = 0f) => new()
    {
        EntityId = 2,
        Position = new Vector3(x, 0f, z),
        LifeState = LifeState.Alive,
    };
}
