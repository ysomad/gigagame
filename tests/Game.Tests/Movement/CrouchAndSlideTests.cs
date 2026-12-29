using Game.Combat;
using Game.Movement;
using Game.Physics;
using Game.Simulation;
using Game.Tests.Fakes;
using static Game.Tests.Fakes.Moves;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Movement;

public class CrouchAndSlideTests
{
    private const InputButtons Crouch = InputButtons.Crouch;
    private const InputButtons Sprint = InputButtons.Sprint;

    [Test]
    public void CrouchWalksAtCrouchSpeedAndLowersTheEye()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);

        Run(ref state, world, Input(Full, 0, Crouch), OneSecond);

        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching));
        Assert.That(Horizontal(state.Velocity), Is.EqualTo(MovementSettings.CrouchSpeed).Within(0.05f));
        Assert.That(Aim.Eye(state).Y - state.Position.Y, Is.EqualTo(MovementSettings.CrouchEyeHeight));
    }

    [Test]
    public void ReleasingCrouchInTheOpenStandsUp()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);
        var tick = Run(ref state, world, Input(0, 0, Crouch), 10);

        Run(ref state, world, Input(0, 0), 1, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
    }

    [Test]
    public void CrouchingOrStandingDoesNotGetUnderTheFence()
    {
        var world = TestMaps.Obstacles();
        var crouched = Settled(world, new Vector3(0f, 0f, TestMaps.FenceZ + 3f));
        var standing = crouched;

        Run(ref crouched, world, Input(Full, 0, Crouch), OneSecond * 2);
        Run(ref standing, world, Input(Full, 0), OneSecond * 2);

        Assert.That(crouched.Position.Z, Is.GreaterThan(TestMaps.FenceZ), "crouched stops at the fence");
        Assert.That(standing.Position.Z, Is.GreaterThan(TestMaps.FenceZ), "standing stops at the fence");
    }

    [Test]
    public void TheCrouchHullFitsUnderTheTunnelAndTheFenceGapDoesNot()
    {
        Assert.That(MovementSettings.CrouchHullHeight, Is.LessThan(TestMaps.TunnelCeiling));
        Assert.That(MovementSettings.CrouchHullHeight, Is.GreaterThan(TestMaps.FenceGap));
        Assert.That(MovementSettings.LowHullHeight, Is.LessThan(TestMaps.FenceGap));
        Assert.That(MovementSettings.CrouchEyeHeight, Is.LessThan(MovementSettings.CrouchHullHeight));
    }

    [Test]
    public void ASlideEndingUnderTheFenceCrawlsOutThenStands()
    {
        var world = TestMaps.Obstacles();
        var state = Settled(world, new Vector3(0f, 0f, TestMaps.FenceZ + 8f));
        var tick = Run(ref state, world, Input(Full, 0, Sprint), OneSecond / 4);
        tick = SlideTap(ref state, world, Full, 0, tick);
        while (state.Position.Z > TestMaps.FenceZ && tick < OneSecond * 3)
        {
            tick = Run(ref state, world, Input(Full, 0, Sprint), 1, tick);
        }

        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding), "under the fence");

        tick = Run(ref state, world, Input(0, 0), 1, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Crawling), "released under the fence");
        Assert.That(Aim.Eye(state).Y - state.Position.Y, Is.EqualTo(MovementSettings.LowEyeHeight));

        while (state.Position.Z > TestMaps.FenceZ - 2f && tick < OneSecond * 6)
        {
            tick = Run(ref state, world, Input(Full, 0), 1, tick);
        }

        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
    }

    [Test]
    public void ACrawlHoldingCrouchRisesToACrouchOnceClear()
    {
        var world = TestMaps.Obstacles();
        var state = Settled(world, new Vector3(0f, 0f, TestMaps.FenceZ + 8f));
        var tick = Run(ref state, world, Input(Full, 0, Sprint), OneSecond / 4);
        tick = SlideTap(ref state, world, Full, 0, tick);
        while (state.Position.Z > TestMaps.FenceZ && tick < OneSecond * 3)
        {
            tick = Run(ref state, world, Input(Full, 0, Sprint), 1, tick);
        }

        state.Velocity = Vector3.Zero;
        tick = Run(ref state, world, Input(0, 0, Crouch), 1, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Crawling), "too slow to slide, no room to crouch");
        Assert.That(state.Position.Z, Is.EqualTo(TestMaps.FenceZ).Within(0.5f), "still under the fence");

        while (state.Position.Z > TestMaps.FenceZ - 2f && tick < OneSecond * 6)
        {
            tick = Run(ref state, world, Input(Full, 0, Crouch), 1, tick);
        }

        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching));
        Assert.That(Horizontal(state.Velocity), Is.EqualTo(MovementSettings.CrouchSpeed).Within(0.05f));
    }

    [Test]
    public void StandingUpIsRefusedUnderTheTunnelAndDoneOnceClear()
    {
        var world = TestMaps.Obstacles();
        var state = Settled(world, new Vector3(0f, 0f, TestMaps.TunnelStartZ - 1f), yaw: FacePlusZ);
        var tick = Run(ref state, world, Input(Full, FacePlusZ, Crouch), OneSecond / 2);
        Assert.That(state.Position.Z, Is.GreaterThan(TestMaps.TunnelStartZ + 0.5f), "inside");

        tick = Run(ref state, world, Input(0, FacePlusZ), 10, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching), "no room to stand");

        // Still not holding crouch: walks on low, and stands once out of the far end.
        while (state.Position.Z < TestMaps.TunnelEndZ + 1f && tick < OneSecond * 10)
        {
            tick = Run(ref state, world, Input(Full, FacePlusZ), 1, tick);
        }

        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
    }

    [Test]
    public void TheThirdQuickCrouchIsRefusedUntilTheCostIsPaid()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);
        var tick = Run(ref state, world, Input(0, 0, Crouch), 1);
        tick = Run(ref state, world, Input(0, 0), 1, tick);
        tick = Run(ref state, world, Input(0, 0, Crouch), 1, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching), "second quick crouch");
        tick = Run(ref state, world, Input(0, 0), 1, tick);

        tick = Run(ref state, world, Input(0, 0, Crouch), 1, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Standing), "third quick crouch");

        tick = Run(ref state, world, Input(0, 0), MovementSettings.CrouchCostTicks, tick);
        Run(ref state, world, Input(0, 0, Crouch), 1, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching), "after a pause");
    }

    [Test]
    public void HoldingCrouchThroughTheRefusalCrouchesOnceTheCostIsPaid()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);
        var tick = Run(ref state, world, Input(0, 0, Crouch), 1);
        tick = Run(ref state, world, Input(0, 0), 1, tick);
        tick = Run(ref state, world, Input(0, 0, Crouch), 1, tick);
        tick = Run(ref state, world, Input(0, 0), 1, tick);

        Run(ref state, world, Input(0, 0, Crouch), MovementSettings.CrouchCostTicks, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching));
    }

    [Test]
    public void SlideStartsFromASprintWithTheBoost()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick);

        SlideTap(ref state, world, Full, 0, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        var boosted = MovementSettings.WalkSpeed + MovementSettings.SlideBoost;
        Assert.That(Horizontal(state.Velocity), Is.GreaterThan(boosted));
    }

    [Test]
    public void NextSlideWaitsForTheCooldown()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick, startZ: TestMaps.ArenaHalfSize - 4f);
        tick = SlideTap(ref state, world, Full, 0, tick);
        tick = Run(ref state, world, Input(Full, 0), 1, tick);
        var endedAt = tick - 1;
        Assert.That(state.SlideReadyTick, Is.EqualTo(endedAt + MovementSettings.SlideCooldownTicks));

        tick = Run(ref state, world, Input(Full, 0, Sprint), OneSecond / 2, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
        tick = SlideTap(ref state, world, Full, 0, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Standing), "no slide during the cooldown");

        tick = Run(ref state, world, Input(Full, 0, Sprint), MovementSettings.SlideCooldownTicks, tick);
        Assert.That(state.SlideReadyTick, Is.Zero);
        var before = Horizontal(state.Velocity);
        SlideTap(ref state, world, Full, 0, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        Assert.That(Horizontal(state.Velocity), Is.GreaterThan(before + MovementSettings.SlideBoost * 0.5f));
    }

    [Test]
    public void JumpOutOfASlideStartsTheCooldown()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick);
        tick = SlideTap(ref state, world, Full, 0, tick);
        Run(ref state, world, Input(Full, 0, Sprint | InputButtons.Jump), 1, tick);

        Assert.That(state.Stance, Is.Not.EqualTo(Stance.Sliding));
        Assert.That(state.SlideReadyTick, Is.EqualTo(tick + MovementSettings.SlideCooldownTicks));
    }

    [Test]
    public void SlideCooldownLeftRunsFromOneToZero()
    {
        var state = new PlayerState { SlideReadyTick = 100 + MovementSettings.SlideCooldownTicks };

        Assert.That(PlayerMovement.SlideCooldownLeft(state, 100), Is.EqualTo(1f));
        Assert.That(
            PlayerMovement.SlideCooldownLeft(state, 100 + MovementSettings.SlideCooldownTicks / 2),
            Is.EqualTo(0.5f).Within(0.01f));
        Assert.That(PlayerMovement.SlideCooldownLeft(state, state.SlideReadyTick), Is.Zero);
        Assert.That(PlayerMovement.SlideCooldownLeft(default, 100), Is.Zero);
    }

    [Test]
    public void SlideSlowsOnFlatGroundAndEndsInACrouch()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick);
        tick = SlideTap(ref state, world, Full, 0, tick);
        var started = Horizontal(state.Velocity);

        tick = Run(ref state, world, Input(0, 0, Sprint | Crouch), OneSecond / 2, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        Assert.That(Horizontal(state.Velocity), Is.LessThan(started));

        Run(ref state, world, Input(0, 0, Sprint | Crouch), OneSecond * 3, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching));
    }

    [Test]
    public void SlideSpeedsUpDownASlope()
    {
        var world = new AnalyticPhysicsWorld();
        var (sin, cos) = MathF.SinCos(20f * MathF.PI / 180f);
        world.AddHalfSpace(new Vector3(0f, cos, sin), Vector3.Zero);
        var normal = new Vector3(0f, cos, sin);
        var reach = MovementSettings.Hull.HalfExtents.Dot(normal.Abs());
        var feetY = reach / normal.Y + 0.01f - MovementSettings.HullHeight / 2f;
        var state = new PlayerState { EntityId = 1, Position = new Vector3(0f, feetY, 0f) };
        var tick = Run(ref state, world, default, OneSecond / 2);
        var horizontalSpeed = MovementSettings.SlideStartSpeed + 1f;
        state.Velocity = new Vector3(0f, -sin, cos) * (horizontalSpeed / cos);
        var floor = TestMaps.Floor();
        var flat = Settled(floor, new Vector3(0f, 0f, -20f), yaw: FacePlusZ);
        flat.Velocity = new Vector3(0f, 0f, horizontalSpeed);

        var slopeTick = SlideTap(ref state, world, Full, FacePlusZ, tick);
        var flatTick = SlideTap(ref flat, floor, Full, FacePlusZ, tick);
        Run(ref state, world, Input(0, FacePlusZ, Sprint), OneSecond, slopeTick);
        Run(ref flat, floor, Input(0, FacePlusZ, Sprint), OneSecond, flatTick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        Assert.That(flat.Stance, Is.EqualTo(Stance.Sliding));
        Assert.That(state.Velocity.Length(), Is.GreaterThan(Horizontal(flat.Velocity) + 2f));
    }

    [Test]
    public void SlidePassesUnderTheFence()
    {
        var world = TestMaps.Obstacles();
        var state = Settled(world, new Vector3(0f, 0f, TestMaps.FenceZ + 8f));
        var tick = Run(ref state, world, Input(Full, 0, Sprint), OneSecond / 4);
        tick = SlideTap(ref state, world, Full, 0, tick);

        Run(ref state, world, Input(Full, 0, Sprint), OneSecond, tick);

        Assert.That(state.Position.Z, Is.LessThan(TestMaps.FenceZ - 1f));
    }

    [Test]
    public void JumpingOutOfASlideKeepsItsSpeed()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick);
        tick = SlideTap(ref state, world, Full, 0, tick);
        tick = Run(ref state, world, Input(Full, 0, Sprint), 10, tick);
        var sliding = Horizontal(state.Velocity);

        Run(ref state, world, Input(Full, 0, InputButtons.Jump), 1, tick);

        Assert.That(state.Velocity.Y, Is.GreaterThan(0f));
        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
        Assert.That(Horizontal(state.Velocity), Is.GreaterThanOrEqualTo(sliding - 0.01f));
    }

    [Test]
    public void ASlideStopsAtAnotherPlayer()
    {
        var world = TestMaps.Floor();
        var other = Settled(world, new Vector3(0f, 0f, -4f), 2);
        var hulls = new[] { PlayerHull.Of(other) };
        var state = Sprinting(world, out var tick);
        state.Position = Vector3.Zero with { Y = state.Position.Y };

        tick = SlideTap(ref state, world, Full, 0, tick, hulls);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        Run(ref state, world, Input(Full, 0, Sprint), OneSecond, tick, hulls);

        Assert.That(state.Position.Z - other.Position.Z, Is.GreaterThanOrEqualTo(MovementSettings.HullHalfWidth * 2f));
    }
}
