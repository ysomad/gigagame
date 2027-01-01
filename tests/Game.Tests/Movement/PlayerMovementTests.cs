using System;

using Game.Movement;
using Game.Physics;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Movement;

public class PlayerMovementTests
{
    private const sbyte Full = PlayerInput.AxisMax;
    private const int OneSecond = SimulationRate.TicksPerSecond;

    [Test]
    public void WalkSpeedIsReachedAndKeptOnTheGround()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);

        Run(ref state, world, new PlayerInput(0, Full, 0, 0), OneSecond * 2);

        Assert.That(Horizontal(state.Velocity), Is.EqualTo(MovementSettings.WalkSpeed).Within(0.05f));
        Assert.That(state.Position.Y, Is.InRange(0f, MovementSettings.GroundProbe));
        Assert.That(PlayerMovement.TryFindGround(world, state.Position, state.Velocity, out _), Is.True);
    }

    [Test]
    public void FrictionStopsAPlayerWithoutInput()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);
        state.Velocity = new Vector3(MovementSettings.WalkSpeed, 0f, 0f);

        Run(ref state, world, default, OneSecond);

        Assert.That(state.Velocity, Is.EqualTo(Vector3.Zero));
    }

    [Test]
    public void JumpApexMatchesJumpSpeedAndGravity()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);
        var groundY = state.Position.Y;
        var apex = groundY;
        PlayerMovement.Step(ref state, new PlayerInput(0, 0, 0, 0, 0, InputButtons.Jump), world);
        for (var i = 0; i < OneSecond; i++)
        {
            PlayerMovement.Step(ref state, default, world);
            apex = MathF.Max(apex, state.Position.Y);
        }

        var expected = MovementSettings.JumpSpeed * MovementSettings.JumpSpeed / (2f * MovementSettings.Gravity);
        Assert.That(apex - groundY, Is.EqualTo(expected).Within(expected * 0.03f));
        Assert.That(state.Position.Y, Is.EqualTo(groundY).Within(MovementSettings.GroundProbe), "landed");
    }

    [Test]
    public void HoldingJumpJumpsOnceAndANewPressJumpsAgain()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);
        var hold = new PlayerInput(0, 0, 0, 0, 0, InputButtons.Jump);

        Assert.That(CountJumps(ref state, world, hold, OneSecond * 3), Is.EqualTo(1));
        PlayerMovement.Step(ref state, default, world);
        Assert.That(CountJumps(ref state, world, hold, 1), Is.EqualTo(1));
    }

    [Test]
    public void AirStrafingGainsSpeedPastWalkSpeed()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, new Vector3(0f, 0f, 30f));
        state.Velocity = new Vector3(0f, 0f, -MovementSettings.WalkSpeed);
        for (var tick = 0; tick < OneSecond * 3; tick++)
        {
            var onGround = PlayerMovement.TryFindGround(world, state.Position, state.Velocity, out _);
            var buttons = onGround && !state.JumpHeld ? InputButtons.Jump : InputButtons.None;
            var input = new PlayerInput(tick, Full, 0, BestStrafeYaw(state.Velocity), 0, buttons);
            PlayerMovement.Step(ref state, input, world);
        }

        Assert.That(Horizontal(state.Velocity), Is.GreaterThan(MovementSettings.WalkSpeed * 1.3f));
    }

    [Test]
    public void HoldingForwardInTheAirAddsAtMostTheAirSpeedCap()
    {
        var world = new AnalyticPhysicsWorld();
        var still = new PlayerState { Position = new Vector3(0f, 100f, 0f) };
        var moving = still with { Velocity = new Vector3(0f, 0f, -MovementSettings.WalkSpeed) };

        Run(ref still, world, new PlayerInput(0, Full, 0, 0), OneSecond);
        Run(ref moving, world, new PlayerInput(0, Full, 0, 0), OneSecond);

        Assert.That(Horizontal(still.Velocity), Is.EqualTo(MovementSettings.AirSpeedCap).Within(0.001f));
        Assert.That(Horizontal(moving.Velocity), Is.EqualTo(MovementSettings.WalkSpeed).Within(0.001f));
    }

    [Test]
    public void SlidingAlongAWallKeepsTheSpeedAlongIt()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(2f, 0f, 0f), new Vector3(0.5f, 50f, 50f));
        var state = new PlayerState { Velocity = new Vector3(5f, 0f, -5f) };

        Run(ref state, world, default, OneSecond / 2);

        Assert.That(state.Velocity.Z, Is.EqualTo(-5f).Within(0.01f));
        Assert.That(state.Velocity.X, Is.InRange(-0.01f, 0.01f));
        Assert.That(state.Position.X, Is.LessThan(1.5f - MovementSettings.HullHalfWidth));
    }

    [Test]
    public void StairsAreClimbed()
    {
        var world = TestMaps.Arena();
        var state = Settled(world, TestMaps.StairsStart + new Vector3(0f, 0f, 1.5f));
        var top = 0f;
        for (var i = 0; i < OneSecond; i++)
        {
            PlayerMovement.Step(ref state, new PlayerInput(i, Full, 0, 0), world);
            top = MathF.Max(top, state.Position.Y);
        }

        Assert.That(top, Is.GreaterThanOrEqualTo(TestMaps.StairRise * TestMaps.StairCount - 0.01f));
    }

    [Test]
    public void LedgeTallerThanAStepBlocks()
    {
        var world = TestMaps.Floor();
        var height = MovementSettings.StepHeight + 0.1f;
        world.AddBox(new Vector3(0f, height / 2f, -3f), new Vector3(3f, height / 2f, 0.5f));
        var state = Settled(world, Vector3.Zero);

        Run(ref state, world, new PlayerInput(0, Full, 0, 0), OneSecond);

        Assert.That(state.Position.Y, Is.LessThan(MovementSettings.GroundProbe));
        Assert.That(state.Position.Z, Is.GreaterThan(-2.5f + MovementSettings.HullHalfWidth - 0.01f));
    }

    [Test]
    public void WalksUpAWalkableSlope()
    {
        var world = new AnalyticPhysicsWorld();
        var normal = SlopeNormal(30f);
        world.AddHalfSpace(normal, Vector3.Zero);
        var state = Settled(world, OnSlope(normal));
        var startY = state.Position.Y;

        Run(ref state, world, new PlayerInput(0, Full, 0, 0), OneSecond);

        Assert.That(state.Position.Y, Is.GreaterThan(startY + 2f));
    }

    [Test]
    public void SlidesOffASteepSlope()
    {
        var world = new AnalyticPhysicsWorld();
        var normal = SlopeNormal(60f);
        world.AddHalfSpace(normal, Vector3.Zero);
        var state = new PlayerState { Position = OnSlope(normal) };

        Assert.That(PlayerMovement.TryFindGround(world, state.Position, state.Velocity, out _), Is.False);
        var startY = state.Position.Y;

        // No input: pushing into it climbs, as surfing a ramp does with Half-Life air acceleration.
        Run(ref state, world, default, OneSecond);
        Assert.That(state.Position.Y, Is.LessThan(startY - 1f));
    }

    [Test]
    public void ThinWallStopsAPlayerAtMaxSpeed()
    {
        var world = new AnalyticPhysicsWorld();
        world.AddBox(new Vector3(0f, 0f, -10f), new Vector3(50f, 50f, 0.05f));
        var state = new PlayerState { Velocity = new Vector3(0f, 0f, -MovementSettings.MaxSpeed) };

        Run(ref state, world, default, OneSecond);

        Assert.That(state.Position.Z, Is.GreaterThan(-10f + 0.05f + MovementSettings.HullHalfWidth - 0.01f));
    }

    /// <summary>
    /// Drifting slowly into a wall while running along it ends a free move just short of the wall;
    /// snapping to the network grid must not round the hull into it (a hull inside a solid ignores it).
    /// </summary>
    [Test]
    public void NeverEndsInsideGeometryWhileHuggingAWallIntoACorner()
    {
        var world = TestMaps.Arena();
        var state = Settled(world, new Vector3(-28f, 0f, TestMaps.ArenaHalfSize - 1f));
        var east = YawAngle.FromRadians(-MathF.PI / 2f);
        for (var tick = 0; tick < OneSecond * 20; tick++)
        {
            var drift = (sbyte)(tick / OneSecond % 4 + 1);
            var buttons = tick % 100 < 5 ? InputButtons.Jump : InputButtons.None;
            PlayerMovement.Step(ref state, new PlayerInput(tick, Full, drift, east, 0, buttons), world);

            var center = state.Position + new Vector3(0f, MovementSettings.HullHeight / 2f, 0f);
            Assert.That(world.Overlaps(MovementSettings.Hull, center, CollisionLayers.World), Is.False, $"tick {tick}");
        }

        Assert.That(state.Position.X, Is.GreaterThan(TestMaps.ArenaHalfSize - 1f), "reached the corner");
    }

    [Test]
    public void ReplayFromASavedStateMatchesSteppingThrough()
    {
        var world = TestMaps.Arena();
        var stepped = Settled(world, new Vector3(-12f, 0f, 3f));
        var saved = stepped;
        for (var tick = 1; tick <= 400; tick++)
        {
            PlayerMovement.Step(ref stepped, Bot(tick), world);
            if (tick == 150)
            {
                saved = stepped;
            }
        }

        for (var tick = 151; tick <= 400; tick++)
        {
            PlayerMovement.Step(ref saved, Bot(tick), world);
        }

        Assert.That(saved, Is.EqualTo(stepped));
    }

    [Test]
    public void StepAllocatesNothing()
    {
        var world = TestMaps.Arena();
        var state = Settled(world, new Vector3(-12f, 0f, 3f));
        PlayerMovement.Step(ref state, Bot(1), world);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var tick = 2; tick < 1000; tick++)
        {
            PlayerMovement.Step(ref state, Bot(tick), world);
        }

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    /// <summary>Runs, turns, strafes and jumps in a fixed pattern.</summary>
    private static PlayerInput Bot(int tick)
    {
        var buttons = tick % 90 < 10 ? InputButtons.Jump : InputButtons.None;
        return new PlayerInput(tick, Full, (sbyte)(tick % 200 - 100), (ushort)(tick * 97), 0, buttons);
    }

    private static PlayerState Settled(IPhysicsWorld world, Vector3 feet)
    {
        var state = new PlayerState { Position = feet + new Vector3(0f, 0.1f, 0f) };
        Run(ref state, world, default, OneSecond / 2);
        return state;
    }

    private static void Run(ref PlayerState state, IPhysicsWorld world, PlayerInput input, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            PlayerMovement.Step(ref state, input.WithTick(i), world);
        }
    }

    private static int CountJumps(ref PlayerState state, IPhysicsWorld world, PlayerInput input, int ticks)
    {
        var jumps = 0;
        for (var i = 0; i < ticks; i++)
        {
            var before = state.Velocity.Y;
            PlayerMovement.Step(ref state, input.WithTick(i), world);
            var rising = MovementSettings.JumpSpeed / 2f;
            jumps += state.Velocity.Y > rising && before <= rising ? 1 : 0;
        }

        return jumps;
    }

    /// <summary>
    /// The yaw that points forward just enough off the velocity that air acceleration adds its whole
    /// amount, which turns the velocity and grows the speed.
    /// </summary>
    private static ushort BestStrafeYaw(Vector3 velocity)
    {
        var flat = new Vector2(velocity.X, velocity.Z);
        var speed = flat.Length();
        var wishSpeed = MovementSettings.WalkSpeed;
        var keep = MovementSettings.AirSpeedCap - MovementSettings.AirAcceleration * SimulationRate.TickDt * wishSpeed;
        var angle = MathF.Acos(Math.Clamp(keep / speed, -1f, 1f));
        var (sin, cos) = MathF.SinCos(angle);
        var direction = new Vector2(flat.X * cos - flat.Y * sin, flat.X * sin + flat.Y * cos) / speed;
        return YawAngle.FromRadians(MathF.Atan2(-direction.X, -direction.Y));
    }

    /// <summary>A slope rising towards -Z, which is forward at yaw 0.</summary>
    private static Vector3 SlopeNormal(float degrees)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        return new Vector3(0f, cos, sin);
    }

    /// <summary>Feet just above the slope at the origin.</summary>
    private static Vector3 OnSlope(Vector3 normal)
    {
        var half = MovementSettings.Hull.HalfExtents;
        var reach = half.Dot(normal.Abs());
        var centerY = reach / normal.Y + 0.01f;
        return new Vector3(0f, centerY - MovementSettings.HullHeight / 2f, 0f);
    }

    private static float Horizontal(Vector3 velocity) => new Vector2(velocity.X, velocity.Z).Length();
}
