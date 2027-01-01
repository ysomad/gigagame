using Game.Movement;
using Game.Simulation;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

using static Game.Tests.Fakes.Moves;

namespace Game.Tests.Movement;

public class SlideKeyTests
{
    private const InputButtons Slide = InputButtons.Slide;

    [Test]
    public void HoldingSlideFromAStandstillOnlyWalks()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);

        Run(ref state, world, Input(Full, 0, Slide), OneSecond * 2);

        Assert.That(state.Stance, Is.EqualTo(Stance.Standing), "held from still: no new press once fast");
        Assert.That(Horizontal(state.Velocity), Is.EqualTo(MovementSettings.WalkSpeed).Within(0.05f));
    }

    [Test]
    public void APressWhileWalkingSlides()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick);

        SlidePress(ref state, world, Full, 0, tick);

        Assert.That(MovementSettings.WalkSpeed, Is.GreaterThanOrEqualTo(MovementSettings.SlideStartSpeed));
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));
    }

    [Test]
    public void SlideInTheAirStrafesLikeWalking()
    {
        var world = TestMaps.Floor();
        var walking = Settled(world, Vector3.Zero);
        walking.Position += new Vector3(0f, 5f, 0f);
        walking.Velocity = new Vector3(0f, 0f, -MovementSettings.WalkSpeed);
        var sliding = walking;

        Run(ref walking, world, new PlayerInput(0, 0, Full, 0), 20);
        Run(ref sliding, world, new PlayerInput(0, 0, Full, 0, 0, Slide), 20);

        Assert.That(sliding.Velocity, Is.EqualTo(walking.Velocity));
        Assert.That(sliding.Stance, Is.EqualTo(Stance.Standing));
    }

    [Test]
    public void APressStandingStillOrSlowDoesNotSlide()
    {
        var world = TestMaps.Floor();
        var still = Settled(world, Vector3.Zero);
        var slow = still;

        SlidePress(ref still, world, 0, 0, 1);
        var tick = Run(ref slow, world, Input(Full / 3, 0), OneSecond);
        SlidePress(ref slow, world, Full / 3, 0, tick);

        Assert.That(still.Stance, Is.EqualTo(Stance.Standing));
        Assert.That(slow.Stance, Is.EqualTo(Stance.Standing));
        Assert.That(Horizontal(slow.Velocity), Is.LessThan(MovementSettings.SlideStartSpeed));
    }

    [Test]
    public void CrouchWhileWalkingOnlyCrouches()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick, startZ: 20f);

        Run(ref state, world, Input(Full, 0, InputButtons.Crouch), 1, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Crouching));
    }

    [Test]
    public void LettingGoOfSlideEndsTheSlideAndStartsTheCooldown()
    {
        var world = TestMaps.Floor();
        var state = Walking(world, out var tick, startZ: 20f);
        tick = SlidePress(ref state, world, Full, 0, tick);
        tick = Run(ref state, world, Input(Full, 0, Slide), 10, tick);
        Assert.That(state.Stance, Is.EqualTo(Stance.Sliding));

        Run(ref state, world, Input(Full, 0), 1, tick);

        Assert.That(state.Stance, Is.EqualTo(Stance.Standing));
        Assert.That(state.SlideReadyTick, Is.EqualTo(tick + MovementSettings.SlideCooldownTicks));
    }
}
