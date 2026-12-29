using Game.Movement;
using Game.Simulation;
using Game.Tests.Fakes;
using static Game.Tests.Fakes.Moves;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Movement;

public class SprintTests
{
    private const InputButtons Sprint = InputButtons.Sprint;

    [Test]
    public void SprintIsFasterThanWalking()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);

        Run(ref state, world, Input(Full, 0, Sprint), OneSecond * 2);

        Assert.That(MovementSettings.SprintSpeed, Is.GreaterThan(MovementSettings.WalkSpeed));
        Assert.That(Horizontal(state.Velocity), Is.EqualTo(MovementSettings.SprintSpeed).Within(0.05f));
    }

    [Test]
    public void SprintWorksBackwards()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);

        Run(ref state, world, Input(-Full, 0, Sprint), OneSecond * 2);

        Assert.That(state.Velocity.Z, Is.EqualTo(MovementSettings.SprintSpeed).Within(0.05f));
    }

    [Test]
    public void LettingGoOfSprintWalksAgain()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick, startZ: 20f);

        Run(ref state, world, Input(Full, 0), OneSecond, tick);

        Assert.That(Horizontal(state.Velocity), Is.EqualTo(MovementSettings.WalkSpeed).Within(0.05f));
    }

    [Test]
    public void SprintInTheAirStrafesLikeWalking()
    {
        var world = TestMaps.Floor();
        var walking = Settled(world, Vector3.Zero);
        walking.Position += new Vector3(0f, 5f, 0f);
        walking.Velocity = new Vector3(0f, 0f, -MovementSettings.WalkSpeed);
        var sprinting = walking;

        Run(ref walking, world, new PlayerInput(0, 0, Full, 0), 20);
        Run(ref sprinting, world, new PlayerInput(0, 0, Full, 0, 0, Sprint), 20);

        Assert.That(sprinting.Velocity, Is.EqualTo(walking.Velocity));
    }

    [Test]
    public void ARepressAfterTheWindowOnlySprints()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick, startZ: 20f);
        tick = Run(ref state, world, Input(Full, 0), 1, tick);
        Assert.That(state.SlideTapUntilTick, Is.EqualTo(tick - 1 + MovementSettings.SlideTapWindowTicks));

        tick = Run(ref state, world, Input(Full, 0), MovementSettings.SlideTapWindowTicks, tick);
        Run(ref state, world, Input(Full, 0, Sprint), 1, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
        Assert.That(state.SlideTapUntilTick, Is.Zero);
    }

    [Test]
    public void ATapStandingStillOrSlowDoesNotSlide()
    {
        var world = TestMaps.Floor();
        var still = Settled(world, Vector3.Zero);
        var slow = still;

        SlideTap(ref still, world, 0, 0, 1);
        var tick = Run(ref slow, world, Input(Full / 3, 0, Sprint), OneSecond);
        SlideTap(ref slow, world, Full / 3, 0, tick);

        Assert.That(still.Stance, Is.EqualTo(Stance.Standing));
        Assert.That(slow.Stance, Is.EqualTo(Stance.Standing));
        Assert.That(Horizontal(slow.Velocity), Is.LessThan(MovementSettings.SlideStartSpeed));
    }

    [Test]
    public void CrouchAtSprintSpeedOnlyCrouches()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick, startZ: 20f);

        Run(ref state, world, Input(Full, 0, Sprint | InputButtons.Crouch), 1, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching));
    }

    [Test]
    public void LettingGoOfSprintEndsTheSlideAndStartsTheCooldown()
    {
        var world = TestMaps.Floor();
        var state = Sprinting(world, out var tick, startZ: 20f);
        tick = SlideTap(ref state, world, Full, 0, tick);
        tick = Run(ref state, world, Input(Full, 0, Sprint), 10, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));

        Run(ref state, world, Input(Full, 0), 1, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
        Assert.That(state.SlideReadyTick, Is.EqualTo(tick + MovementSettings.SlideCooldownTicks));
        Assert.That(state.SlideTapUntilTick, Is.Zero, "a slide's end opens no new window");
    }
}
