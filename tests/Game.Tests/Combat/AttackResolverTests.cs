using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Physics;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Simulation.Poses;
using Game.Tests.Fakes;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat;

/// <summary>Against <see cref="PoseBank.CreateDefault"/>: a still body from the hull, lowered per stance.</summary>
public class AttackResolverTests
{
    private static readonly Vector3 Eye = new(0f, MovementSettings.EyeHeight, 0f);
    private static readonly Vector3 Forward = Aim.Direction(0, 0);
    private static readonly float Range = WeaponCatalog.Stats(WeaponId.Pistol1).Range;

    /// <summary>Chest height of a standing player.</summary>
    public static readonly float Chest = 0.7f * MovementSettings.HullHeight;

    /// <summary>Beside the chest, where a standing player's arm hangs.</summary>
    private static readonly float ArmSide = 0.25f * MovementSettings.PlayerScale;

    private AnalyticPhysicsWorld _world = null!;

    [SetUp]
    public void SetUp()
    {
        _world = TestMaps.Floor();
    }

    [Test]
    public void ShotAtTheBodyHitsTheChest()
    {
        var targets = new[] { Target(-10f) };
        var down = Aim.Direction(0, PitchAngle.FromRadians(-0.05f));

        Assert.That(Find(down, targets, out var part), Is.Zero);
        Assert.That(part, Is.EqualTo(BodyPart.Chest));
    }

    [Test]
    public void ShotAtEyeLevelOfAStandingTargetIsAHeadshot()
    {
        var targets = new[] { Target(-10f) };

        Find(Forward, targets, out var part);

        Assert.That(part, Is.EqualTo(BodyPart.Head));
    }

    [TestCase(Stance.Standing)]
    [TestCase(Stance.Crouching)]
    [TestCase(Stance.Sliding)]
    public void TheTopOfEveryStanceIsTheHead(Stance stance)
    {
        var targets = new[] { Target(-10f, pose: StillPose(stance)) };
        var top = new Vector3(0f, MovementSettings.HullHeightOf(stance) - 0.05f, 0f);

        Assert.That(PartAt(targets, top, Forward), Is.EqualTo(BodyPart.Head));
    }

    [Test]
    public void EachHeightOfAStandingBodyIsItsPart()
    {
        var targets = new[] { Target(-10f) };

        var leg = new Vector3(0.09f * MovementSettings.PlayerScale, 0.3f * MovementSettings.HullHeight, 0f);

        Assert.That(PartAt(targets, new Vector3(0f, Chest, 0f), Forward), Is.EqualTo(BodyPart.Chest));
        Assert.That(PartAt(targets, leg, Forward), Is.EqualTo(BodyPart.Legs));
    }

    [Test]
    public void AShotBesideTheChestHitsTheArm()
    {
        var targets = new[] { Target(-10f) };

        Assert.That(PartAt(targets, new Vector3(ArmSide, Chest, 0f), Forward), Is.EqualTo(BodyPart.Hands));
        Assert.That(PartAt(targets, new Vector3(-ArmSide, Chest, 0f), Forward), Is.EqualTo(BodyPart.Hands));
    }

    [Test]
    public void TheBodyTurnsWithThePlayer()
    {
        var sideOn = new[] { Target(-10f, yaw: YawAngle.FromRadians(MathF.PI / 2f)) };
        var from = new Vector3(ArmSide, Chest, 0f);

        Assert.That(
            AttackResolver.FindTarget(from, Forward, Range, _world, sideOn, out _, out _),
            Is.EqualTo(-1),
            "seen side-on, the arms are in front and behind");
    }

    [Test]
    public void AShotFromTheSideHitsTheArmBeforeTheChest()
    {
        var targets = new[] { Target(0f, x: -10f) };
        var west = Aim.Direction(YawAngle.FromRadians(MathF.PI / 2f), 0);

        Assert.That(PartAt(targets, new Vector3(0f, Chest, 0f), west), Is.EqualTo(BodyPart.Hands));
    }

    [Test]
    public void ShotThatMissesHitsNothing()
    {
        var targets = new[] { Target(-10f) };
        var aside = Aim.Direction(YawAngle.FromRadians(0.3f), 0);

        Assert.That(Find(aside, targets, out _), Is.EqualTo(-1));
    }

    [Test]
    public void AShotPastTheHeadMissesThoughTheHullWouldBeHit()
    {
        var head = PoseBank.For(BodyId.Male).Radius(0);
        var pastTheHead = new[] { Target(-10f, x: head + 0.02f) };
        var onTheHead = new[] { Target(-10f, x: head - 0.02f) };

        Assert.That(head + 0.02f, Is.LessThan(MovementSettings.HullHalfWidth));
        Assert.That(Find(Forward, pastTheHead, out _), Is.EqualTo(-1));
        Assert.That(Find(Forward, onTheHead, out _), Is.Zero);
    }

    [Test]
    public void TheHitboxFollowsThePose()
    {
        var crouched = new[] { Target(-10f, pose: StillPose(Stance.Crouching)) };
        var blending = new[]
        {
            Target(-10f, pose: new PlayerPose
            {
                Clip = PoseClip.CrouchIdle,
                FromClip = PoseClip.Idle,
                BlendTicks = (byte)PlayerAnimation.BlendTicks,
            }),
        };

        Assert.That(Find(Forward, crouched, out _), Is.EqualTo(-1), "a level shot passes over a crouch");
        Assert.That(Find(Forward, blending, out _), Is.Zero, "just starting to crouch, the head is still up");
    }

    [Test]
    public void AWallBetweenStopsTheShot()
    {
        _world.AddBox(new Vector3(0f, 1f, -5f), new Vector3(2f, 1f, 0.1f));
        var targets = new[] { Target(-10f) };

        Assert.That(Find(Forward, targets, out _), Is.EqualTo(-1));
    }

    [Test]
    public void TheShotEndsWhereItStops()
    {
        var targets = new[] { Target(-10f) };
        var aside = Aim.Direction(YawAngle.FromRadians(0.3f), 0);

        AttackResolver.FindTarget(Eye, Forward, Range, _world, targets, out _, out var onTarget);
        AttackResolver.FindTarget(Eye, aside, Range, _world, targets, out _, out var nothing);
        _world.AddBox(new Vector3(0f, 1f, -5f), new Vector3(2f, 1f, 0.1f));
        AttackResolver.FindTarget(Eye, Forward, Range, _world, targets, out _, out var onWall);

        Assert.That(onTarget.Z, Is.EqualTo(-10f + PoseBank.For(BodyId.Male).Radius(0)).Within(1e-3f), "on the face");
        Assert.That(nothing.DistanceTo(Eye), Is.EqualTo(Range).Within(1e-3f));
        Assert.That(onWall.Z, Is.EqualTo(-4.9f).Within(1e-3f));
    }

    [Test]
    public void ThePlayerInFrontTakesTheShot()
    {
        var targets = new[] { Target(-10f), Target(-4f) };

        Assert.That(Find(Forward, targets, out _), Is.EqualTo(1));
    }

    [Test]
    public void AnEyeInsideATargetHitsIt()
    {
        var targets = new[] { Target(0f) };

        Assert.That(Find(Forward, targets, out _), Is.Zero);
    }

    [Test]
    public void PosedOnceTheTargetsAreHitAsUnposed()
    {
        var targets = new[] { Target(-10f), Target(-6f, x: 0.6f, yaw: YawAngle.FromRadians(1f)) };
        var hitboxes = new HitboxCache(targets.Length);
        hitboxes.Reset(targets);
        for (var turn = -0.2f; turn <= 0.2f; turn += 0.01f)
        {
            for (var pitch = -0.3f; pitch <= 0.1f; pitch += 0.02f)
            {
                var direction = Aim.Direction(YawAngle.FromRadians(turn), PitchAngle.FromRadians(pitch));
                var plain = AttackResolver.FindTarget(
                    Eye, direction, Range, _world, targets, out var part, out var end);
                var cached = AttackResolver.FindTarget(
                    Eye, direction, Range, 0f, _world, targets, hitboxes, true, out var cachedPart, out var cachedEnd);

                Assert.That((cached, cachedPart), Is.EqualTo((plain, part)), $"{turn} {pitch}");
                Assert.That(cachedEnd.DistanceTo(end), Is.LessThan(1e-4f));
            }
        }
    }

    [Test]
    public void AMissThatNeedsNoEndCastsNoRay()
    {
        var world = new CountingWorld(_world);
        var targets = new[] { Target(-10f) };
        var aside = Aim.Direction(YawAngle.FromRadians(0.3f), 0);

        Assert.That(
            AttackResolver.FindTarget(Eye, aside, Range, 0f, world, targets, null, false, out _, out _),
            Is.EqualTo(-1));
        Assert.That(world.Rays, Is.Zero);
        AttackResolver.FindTarget(Eye, aside, Range, 0f, world, targets, null, true, out _, out _);
        Assert.That(world.Rays, Is.EqualTo(1));
    }

    [Test]
    public void AThickShotHitsWhereAThinOneJustMisses()
    {
        const float thick = 0.1f;
        var targets = new[] { Target(-10f) };
        var turn = 0f;
        while (AttackResolver.FindTarget(Eye, Turned(turn), Range, 0f, _world, targets, null, false, out _, out _) == 0)
        {
            turn += 0.001f;
        }

        Assert.That(
            AttackResolver.FindTarget(Eye, Turned(turn), Range, thick, _world, targets, null, false, out _, out _),
            Is.Zero);
        var farOff = Turned(turn + 2f * thick / 10f);
        Assert.That(
            AttackResolver.FindTarget(Eye, farOff, Range, thick, _world, targets, null, false, out _, out _),
            Is.EqualTo(-1),
            "twice its thickness away");
    }

    [Test]
    public void AWallStopsAThickShot()
    {
        _world.AddBox(new Vector3(0f, 1f, -5f), new Vector3(2f, 1f, 0.1f));
        var targets = new[] { Target(-10f) };

        Assert.That(
            AttackResolver.FindTarget(Eye, Forward, Range, 0.1f, _world, targets, null, true, out _, out _),
            Is.EqualTo(-1));
    }

    [Test]
    public void AWallBeforeTheTargetStillStopsAShotThatNeedsNoEnd()
    {
        _world.AddBox(new Vector3(0f, 1f, -5f), new Vector3(2f, 1f, 0.1f));
        var targets = new[] { Target(-10f) };

        Assert.That(
            AttackResolver.FindTarget(Eye, Forward, Range, 0f, _world, targets, null, false, out _, out _),
            Is.EqualTo(-1));
        Assert.That(
            AttackResolver.FindTarget(Eye, Forward, 20f, 0f, _world, new[] { Target(-4f) }, null, false, out _, out _),
            Is.Zero,
            "the wall is behind this one");
    }

    private sealed class CountingWorld : IPhysicsWorld
    {
        private readonly IPhysicsWorld _inner;

        public CountingWorld(IPhysicsWorld inner) => _inner = inner;

        public int Rays { get; private set; }

        public bool RayCast(Vector3 from, Vector3 to, uint collisionMask, out PhysicsHit hit)
        {
            Rays++;
            return _inner.RayCast(from, to, collisionMask, out hit);
        }

        public bool ShapeCast(
            in ShapeDescription shape, Vector3 from, Vector3 motion, uint collisionMask, out PhysicsHit hit) =>
            _inner.ShapeCast(shape, from, motion, collisionMask, out hit);

        public bool Overlaps(in ShapeDescription shape, Vector3 position, uint collisionMask) =>
            _inner.Overlaps(shape, position, collisionMask);
    }

    private int Find(Vector3 direction, PlayerState[] targets, out BodyPart part) =>
        AttackResolver.FindTarget(Eye, direction, Range, _world, targets, out part, out _);

    private BodyPart PartAt(PlayerState[] targets, Vector3 from, Vector3 direction)
    {
        Assert.That(AttackResolver.FindTarget(from, direction, Range, _world, targets, out var part, out _), Is.Zero);
        return part;
    }

    private static PlayerPose StillPose(Stance stance) => new()
    {
        Clip = stance switch
        {
            Stance.Crouching => PoseClip.CrouchIdle,
            Stance.Sliding => PoseClip.Slide,
            _ => PoseClip.Idle,
        },
    };

    private static Vector3 Turned(float radians) => Aim.Direction(YawAngle.FromRadians(radians), 0);

    private static PlayerState Target(float z, float x = 0f, ushort yaw = 0, PlayerPose pose = default) => new()
    {
        EntityId = 2,
        Position = new Vector3(x, 0f, z),
        Yaw = yaw,
        LifeState = LifeState.Alive,
        Pose = pose,
    };
}
