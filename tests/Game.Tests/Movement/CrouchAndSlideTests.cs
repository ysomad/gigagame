using System;

using Game.Combat;
using Game.Movement;
using Game.Physics;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

using static Game.Tests.Fakes.Moves;

namespace Game.Tests.Movement;

public class CrouchAndSlideTests
{
    private const InputButtons Crouch = InputButtons.Crouch;
    private const InputButtons Slide = InputButtons.Slide;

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
        var tick = Run(ref state, world, Input(Full, 0, Slide), OneSecond / 4);
        tick = SlidePress(ref state, world, Full, 0, tick);
        while (state.Position.Z > TestMaps.FenceZ && tick < OneSecond * 3)
        {
            tick = Run(ref state, world, Input(Full, 0, Slide), 1, tick);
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
        var tick = Run(ref state, world, Input(Full, 0, Slide), OneSecond / 4);
        tick = SlidePress(ref state, world, Full, 0, tick);
        while (state.Position.Z > TestMaps.FenceZ && tick < OneSecond * 3)
        {
            tick = Run(ref state, world, Input(Full, 0, Slide), 1, tick);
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
    public void SlideStartsFromAWalkWithTheBoost()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);

        SlidePress(ref state, world, Full, 0, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        var boosted = MovementSettings.WalkSpeed + MovementSettings.SlideBoost * 0.9f;
        Assert.That(Horizontal(state.Velocity), Is.GreaterThan(boosted), "a tick of slide friction taken");
    }

    [Test]
    public void NextSlideWaitsForTheCooldown()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick, startZ: TestMaps.ArenaHalfSize - 4f);
        tick = SlidePress(ref state, world, Full, 0, tick);
        tick = Run(ref state, world, Input(Full, 0), 1, tick);
        var endedAt = tick - 1;
        Assert.That(state.SlideReadyTick, Is.EqualTo(endedAt + MovementSettings.SlideCooldownTicks));

        tick = Run(ref state, world, Input(Full, 0, Slide), OneSecond / 2, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
        tick = SlidePress(ref state, world, Full, 0, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Standing), "no slide during the cooldown");

        // Waits standing: walking through the whole cooldown would reach the arena's wall.
        tick = Run(ref state, world, Input(0, 0), MovementSettings.SlideCooldownTicks, tick);
        Assert.That(state.SlideReadyTick, Is.Zero);
        tick = Run(ref state, world, Input(Full, 0, Slide), OneSecond, tick);
        var before = Horizontal(state.Velocity);
        SlidePress(ref state, world, Full, 0, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        Assert.That(Horizontal(state.Velocity), Is.GreaterThan(before + MovementSettings.SlideBoost * 0.5f));
    }

    [Test]
    public void JumpOutOfASlideStartsTheCooldown()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);
        tick = SlidePress(ref state, world, Full, 0, tick);
        Run(ref state, world, Input(Full, 0, Slide | InputButtons.Jump), 1, tick);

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
        var state = Walking(world, out var tick);
        tick = SlidePress(ref state, world, Full, 0, tick);
        var started = Horizontal(state.Velocity);

        tick = Run(ref state, world, Input(0, 0, Slide | Crouch), OneSecond / 2, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        Assert.That(Horizontal(state.Velocity), Is.LessThan(started));

        Run(ref state, world, Input(0, 0, Slide | Crouch), OneSecond * 3, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching));
    }

    [Test]
    public void TurningTheViewDoesNotSteerASlide()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);
        tick = SlidePress(ref state, world, Full, 0, tick);
        var start = new Vector2(state.Velocity.X, state.Velocity.Z).Normalized();

        // The view kept a quarter turn left of the slide, pushing forward.
        for (var i = 0; i < OneSecond / 2; i++, tick++)
        {
            var heading = MathF.Atan2(-state.Velocity.X, -state.Velocity.Z);
            var yaw = YawAngle.FromRadians(heading + MathF.PI / 2f);
            Run(ref state, world, Input(Full, yaw, Slide), 1, tick);
        }

        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        var end = new Vector2(state.Velocity.X, state.Velocity.Z).Normalized();
        Assert.That(MathF.Acos(Math.Clamp(start.Dot(end), -1f, 1f)), Is.LessThan(0.5f * MathF.PI / 180f));
    }

    [Test]
    public void HoldingForwardDoesNotKeepASlideGoing()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);
        tick = SlidePress(ref state, world, Full, 0, tick);

        Run(ref state, world, Input(Full, 0, Slide), OneSecond, tick);

        Assert.That(state.Stance, Is.Not.EqualTo(Stance.Sliding));
    }

    [Test]
    public void FrictionRisesOnceTheEasyPartOfASlideIsOver()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);
        tick = SlidePress(ref state, world, Full, 0, tick);
        Assert.That(state.SlideEasyUntilTick, Is.GreaterThan(tick));

        var easyFrom = Horizontal(state.Velocity);
        tick = Run(ref state, world, Input(0, 0, Slide), 10, tick);
        var easyDrop = easyFrom - Horizontal(state.Velocity);
        tick = Run(ref state, world, Input(0, 0, Slide), (int)(state.SlideEasyUntilTick - tick) + 1, tick);
        Assert.That(state.SlideEasyUntilTick, Is.Zero);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));

        var lateFrom = Horizontal(state.Velocity);
        Run(ref state, world, Input(0, 0, Slide), 10, tick);
        var lateDrop = lateFrom - Horizontal(state.Velocity);
        Assert.That(lateDrop, Is.GreaterThan(easyDrop * 2f));
    }

    [Test]
    public void StrafingTurnsASlideWithoutSpeedingItUp()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);
        tick = SlidePress(ref state, world, Full, 0, tick);
        var start = new Vector2(state.Velocity.X, state.Velocity.Z);
        var turnSeconds = 0.25f;
        var straight = state;
        Run(ref straight, world, Input(0, 0, Slide), (int)(OneSecond * turnSeconds), tick);

        var right = new PlayerInput(0, 0, Full, 0, 0, Slide);
        Run(ref state, world, right, (int)(OneSecond * turnSeconds), tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        var end = new Vector2(state.Velocity.X, state.Velocity.Z);
        var turned = MathF.Atan2(start.Cross(end), start.Dot(end)) * 180f / MathF.PI;
        Assert.That(turned, Is.EqualTo(MovementSettings.SlideTurnRate * turnSeconds).Within(1f), "to the right");
        Assert.That(Horizontal(state.Velocity), Is.EqualTo(Horizontal(straight.Velocity)).Within(0.05f));
    }

    [Test]
    public void TheViewTurnsNoFurtherThanTheLookLimitFromASlide()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);
        tick = SlidePress(ref state, world, Full, 0, tick);
        var heading = MathF.Atan2(-state.Velocity.X, -state.Velocity.Z);
        var tooFar = YawAngle.FromRadians(heading + (MovementSettings.SlideLookLimit + 60f) * MathF.PI / 180f);

        Run(ref state, world, Input(0, tooFar, Slide), 1, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        var turned = YawAngle.Difference(YawAngle.FromRadians(heading), state.Yaw) * 180f / MathF.PI;
        Assert.That(turned, Is.EqualTo(MovementSettings.SlideLookLimit).Within(0.1f), "to the left");
    }

    [Test]
    public void TheViewIsFreeOutsideASlide()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out _);
        var behind = (ushort)(state.Yaw + 32768);

        Assert.That(PlayerMovement.LimitYaw(state, behind), Is.EqualTo(behind));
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

        var slopeTick = SlidePress(ref state, world, Full, FacePlusZ, tick);
        var flatTick = SlidePress(ref flat, floor, Full, FacePlusZ, tick);
        var started = state.Velocity.Length();
        Run(ref state, world, Input(0, FacePlusZ, Slide), OneSecond * 2, slopeTick);
        Run(ref flat, floor, Input(0, FacePlusZ, Slide), OneSecond * 2, flatTick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding), "downhill keeps sliding");
        Assert.That(flat.Stance, Is.Not.EqualTo(Stance.Sliding), "flat ends");
        Assert.That(state.Velocity.Length(), Is.GreaterThan(started / 2f), "still fast");
    }

    [Test]
    public void SlidePassesUnderTheFence()
    {
        var world = TestMaps.Obstacles();
        var state = Settled(world, new Vector3(0f, 0f, TestMaps.FenceZ + 8f));
        var tick = Run(ref state, world, Input(Full, 0, Slide), OneSecond / 4);
        tick = SlidePress(ref state, world, Full, 0, tick);

        Run(ref state, world, Input(Full, 0, Slide), OneSecond, tick);

        Assert.That(state.Position.Z, Is.LessThan(TestMaps.FenceZ - 1f));
    }

    [Test]
    public void JumpingOutOfASlideKeepsItsSpeed()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);
        tick = SlidePress(ref state, world, Full, 0, tick);
        tick = Run(ref state, world, Input(Full, 0, Slide), 10, tick);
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
        var state = Walking(world, out var tick);
        state.Position = Vector3.Zero with { Y = state.Position.Y };

        tick = SlidePress(ref state, world, Full, 0, tick, hulls);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
        Run(ref state, world, Input(Full, 0, Slide), OneSecond, tick, hulls);

        Assert.That(state.Position.Z - other.Position.Z, Is.GreaterThanOrEqualTo(MovementSettings.HullHalfWidth * 2f));
    }
}
