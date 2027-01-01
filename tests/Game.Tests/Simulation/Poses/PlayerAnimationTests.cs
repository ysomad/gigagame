using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;
using Game.Simulation.Poses;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

using static Game.Tests.Fakes.Moves;

namespace Game.Tests.Simulation.Poses;

/// <summary>With <see cref="PoseBank.CreateDefault"/>: every clip lasts a second and has no stride.</summary>
public class PlayerAnimationTests
{
    private static readonly int StepsPerTick = PlayerPose.PhaseSteps / SimulationRate.TicksPerSecond;

    [Test]
    public void MovementPicksTheLoop()
    {
        Assert.That(Played(Input(0, 0), 10), Is.EqualTo(PoseClip.Idle));
        Assert.That(Played(Input(Full, 0), OneSecond), Is.EqualTo(PoseClip.Run));
        Assert.That(Played(Input(0, 0, InputButtons.Crouch), 10), Is.EqualTo(PoseClip.CrouchIdle));
        Assert.That(Played(Input(Full, 0, InputButtons.Crouch), OneSecond), Is.EqualTo(PoseClip.CrouchMove));
        Assert.That(Played(Input(0, 0, InputButtons.Scope), 10), Is.EqualTo(PoseClip.Aim));
        Assert.That(Played(Input(0, 0, InputButtons.Jump), 10), Is.EqualTo(PoseClip.JumpStart));
    }

    [Test]
    public void AChangeOfClipBlendsThenForgetsTheOldClip()
    {
        var state = Standing(Vector3.Zero);
        Step(ref state);
        state.Velocity = new Vector3(0f, 0f, -MovementSettings.WalkSpeed);

        Step(ref state);

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Run));
        Assert.That(state.Pose.FromClip, Is.EqualTo(PoseClip.Idle));
        Assert.That(state.Pose.BlendTicks, Is.EqualTo(PlayerAnimation.BlendTicks));
        for (var i = 0; i < PlayerAnimation.BlendTicks; i++)
        {
            Step(ref state);
        }

        Assert.That(state.Pose, Is.EqualTo(new PlayerPose
        {
            Clip = PoseClip.Run,
            Phase = (ushort)(StepsPerTick * (PlayerAnimation.BlendTicks + 1)),
        }));
    }

    [Test]
    public void WalkingBackwardsPlaysTheLoopBackwards()
    {
        var forwards = Standing(new Vector3(0f, 0f, -MovementSettings.WalkSpeed));
        var backwards = Standing(new Vector3(0f, 0f, MovementSettings.WalkSpeed));
        for (var i = 0; i < SimulationRate.TicksPerSecond / 4; i++)
        {
            Step(ref forwards);
            Step(ref backwards);
        }

        Assert.That(forwards.Pose.Clip, Is.EqualTo(PoseClip.Run));
        Assert.That(forwards.Pose.Phase, Is.EqualTo(StepsPerTick * SimulationRate.TicksPerSecond / 4));
        Assert.That(backwards.Pose.Phase, Is.EqualTo(PlayerPose.PhaseSteps - forwards.Pose.Phase));
    }

    [Test]
    public void ChangingDirectionWithAMoveKeyHeldKeepsWalking()
    {
        var held = Standing(new Vector3(MovementSettings.WalkSpeed, 0f, 0f));
        Step(ref held);
        var phase = held.Pose.Phase;
        held.Velocity = Vector3.Zero;
        var let = held;

        Step(ref held, wantsToMove: true);
        Step(ref let);

        Assert.That(held.Pose.Clip, Is.EqualTo(PoseClip.Run));
        Assert.That(held.Pose.Phase, Is.Not.EqualTo(phase), "the stride goes on");
        Assert.That(let.Pose.Clip, Is.EqualTo(PoseClip.Idle));
    }

    [Test]
    public void ReversingAStrafeKeepsRunning()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);
        var tick = Run(ref state, world, new PlayerInput(0, 0, Full, 0, 0, InputButtons.None), OneSecond / 2);
        for (var i = 0; i < OneSecond / 2; i++, tick++)
        {
            Run(ref state, world, new PlayerInput(0, 0, -Full, 0, 0, InputButtons.None), 1, tick);
            Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Run), $"tick {i} of the reversal");
        }
    }

    [Test]
    public void StrafingWalksForwards()
    {
        var state = Standing(Along(100f, MovementSettings.WalkSpeed));
        Step(ref state);
        var phase = state.Pose.Phase;

        Step(ref state);

        Assert.That((short)(state.Pose.Phase - phase), Is.GreaterThan(0));
    }

    [Test]
    public void WalkingLoopsHandOverInStep()
    {
        var state = Standing(new Vector3(0f, 0f, -MovementSettings.WalkSpeed));
        for (var i = 0; i < 10; i++)
        {
            Step(ref state);
        }

        var phase = state.Pose.Phase;
        state.Stance = Stance.Crouching;
        Step(ref state, Stance.Crouching);

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.CrouchMove));
        Assert.That(state.Pose.Phase, Is.Not.EqualTo(phase), "the stride goes on");
        Assert.That(state.Pose.FromClip, Is.EqualTo(PoseClip.Run));
    }

    [Test]
    public void AChangeInTheMiddleOfABlendBlendsFromTheClipThatShowsMore()
    {
        var state = Standing(Vector3.Zero);
        Step(ref state);
        state.Velocity = new Vector3(0f, 0f, -MovementSettings.WalkSpeed);
        Step(ref state);
        state.Stance = Stance.Crouching;

        Step(ref state, Stance.Crouching);

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.CrouchMove));
        Assert.That(state.Pose.FromClip, Is.EqualTo(PoseClip.Idle), "idle still shows the most");
        Assert.That(state.Pose.BlendTicks, Is.EqualTo(PlayerAnimation.BlendTicks - 1));
    }

    [Test]
    public void GoingLowEntersTheSlideAndGettingUpExitsIt()
    {
        var state = Standing(new Vector3(0f, 0f, -MovementSettings.WalkSpeed));
        state.Stance = Stance.Sliding;

        Step(ref state, Stance.Standing);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.SlideStart));
        for (var i = 0; i < SimulationRate.TicksPerSecond; i++)
        {
            Step(ref state, Stance.Sliding);
        }

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Slide), "the entry ran out");
        state.Stance = Stance.Crouching;
        state.Velocity = Vector3.Zero;
        Step(ref state, Stance.Sliding);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.SlideExit));
        for (var i = 0; i < SimulationRate.TicksPerSecond; i++)
        {
            Step(ref state, Stance.Crouching);
        }

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.CrouchIdle), "the exit ran out");
    }

    [Test]
    public void AReloadStandingStillLastsTheReload()
    {
        var reloadTicks = WeaponCatalog.Stats(WeaponId.Pistol1).ReloadTicks;
        var state = Standing(Vector3.Zero);
        state.ReloadEndTick = reloadTicks;

        Step(ref state, wasReloading: false);
        for (var i = 1; i < reloadTicks - 1; i++)
        {
            Step(ref state);
        }

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Reload));
        Step(ref state);
        Step(ref state);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Idle));
    }

    [Test]
    public void MovingCutsTheReloadClipShort()
    {
        var state = Standing(Vector3.Zero);
        state.ReloadEndTick = 100;
        Step(ref state, wasReloading: false);
        state.Velocity = new Vector3(0f, 0f, -MovementSettings.WalkSpeed);

        Step(ref state);

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Run));
    }

    [Test]
    public void TheDeadKeepTheirPose()
    {
        var state = Standing(new Vector3(0f, 0f, -MovementSettings.WalkSpeed));
        Step(ref state);
        state.LifeState = LifeState.Dead;
        var pose = state.Pose;

        Step(ref state);

        Assert.That(state.Pose.Clip, Is.EqualTo(pose.Clip));
        Assert.That(state.Pose.Phase, Is.EqualTo(pose.Phase));
    }

    [Test]
    public void AJumpTakesOffHangsAndLandsStandingStill()
    {
        var state = Standing(new Vector3(0f, MovementSettings.JumpSpeed, 0f));

        Step(ref state, onGround: false);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.JumpStart));
        for (var i = 0; i < SimulationRate.TicksPerSecond; i++)
        {
            Step(ref state, onGround: false);
        }

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Jump), "the take-off ran out");
        state.Velocity = Vector3.Zero;
        Step(ref state);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.JumpLand));
        for (var i = 0; i < SimulationRate.TicksPerSecond; i++)
        {
            Step(ref state);
        }

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Idle), "the landing ran out");
    }

    [Test]
    public void FallingOffAnEdgeSkipsTheTakeOff()
    {
        var state = Standing(new Vector3(0f, -1f, 0f));

        Step(ref state, onGround: false);

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Jump));
    }

    [Test]
    public void LandingOnTheRunKeepsRunning()
    {
        var state = Standing(new Vector3(0f, 0f, -MovementSettings.WalkSpeed));
        state.Pose = new PlayerPose { Clip = PoseClip.Jump };

        Step(ref state);

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Run));
    }

    [TestCase(PoseClip.GetUp)]
    [TestCase(PoseClip.JumpLand)]
    public void ClipsPlayedStandingStillRunOutOrAreCutByMoving(PoseClip clip)
    {
        var still = Standing(Vector3.Zero);
        still.Pose = new PlayerPose { Clip = clip };
        var moving = Standing(new Vector3(0f, 0f, -MovementSettings.WalkSpeed));
        moving.Pose = still.Pose;

        Step(ref still);
        Step(ref moving);
        Assert.That(still.Pose.Clip, Is.EqualTo(clip));
        Assert.That(moving.Pose.Clip, Is.EqualTo(PoseClip.Run));
        for (var i = 0; i < SimulationRate.TicksPerSecond; i++)
        {
            Step(ref still);
        }

        Assert.That(still.Pose.Clip, Is.EqualTo(PoseClip.Idle));
    }

    [Test]
    public void TheDeadPlayTheirDeathAndStayDown()
    {
        var state = Standing(Vector3.Zero);
        state.LifeState = LifeState.Dead;
        PlayerAnimation.Die(ref state);
        for (var i = 0; i < SimulationRate.TicksPerSecond * 2; i++)
        {
            Step(ref state);
        }

        Assert.That(state.Pose, Is.EqualTo(new PlayerPose
        {
            Clip = PoseClip.Death,
            Phase = PlayerPose.PhaseSteps - 1,
        }));
    }

    [Test]
    public void TheSameInputsGiveTheSamePose()
    {
        var world = TestMaps.Floor();
        var first = Settled(world, Vector3.Zero);
        var second = first;

        var tick = Run(ref first, world, Input(Full, 1000, InputButtons.Slide), OneSecond);
        Run(ref first, world, Input(0, 1000, InputButtons.Crouch), 20, tick);
        tick = Run(ref second, world, Input(Full, 1000, InputButtons.Slide), OneSecond);
        Run(ref second, world, Input(0, 1000, InputButtons.Crouch), 20, tick);

        Assert.That(first.Pose, Is.EqualTo(second.Pose));
    }

    private static PoseClip Played(in PlayerInput input, int ticks)
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);
        Run(ref state, world, input, ticks);
        return state.Pose.Clip;
    }

    [Test]
    public void AStrikePlaysOnceThroughRunningThenHandsBackToTheLoop()
    {
        var state = Standing(new Vector3(0f, 0f, -MovementSettings.WalkSpeed));
        Step(ref state, wantsToMove: true);

        Step(ref state, wantsToMove: true, struck: true);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Strike));
        Assert.That(state.Pose.Phase, Is.EqualTo(StepsPerTick));
        for (var i = 1; i < SimulationRate.TicksPerSecond - 1; i++)
        {
            Step(ref state, wantsToMove: true);
            Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Strike), "moving does not cut it");
        }

        Step(ref state, wantsToMove: true);
        Step(ref state, wantsToMove: true);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Run));
    }

    [Test]
    public void DeathCutsAStrike()
    {
        var state = Standing(Vector3.Zero);
        Step(ref state, struck: true);

        PlayerAnimation.Die(ref state);

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Death));
    }

    [Test]
    public void AnEmoteHoldsStandingStillUntilItsKeyAgain()
    {
        var state = Standing(Vector3.Zero);
        Step(ref state);

        Step(ref state, emote: PoseClip.TPose);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.TPose));
        for (var i = 0; i < SimulationRate.TicksPerSecond * 2; i++)
        {
            Step(ref state);
        }

        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.TPose), "held, looping");
        Step(ref state, emote: PoseClip.TPose);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Idle));
    }

    [Test]
    public void MovingScopingOrAttackingEndsAnEmote()
    {
        var moved = Emoting();
        moved.Velocity = new Vector3(0f, 0f, -MovementSettings.WalkSpeed);
        Step(ref moved, wantsToMove: true);
        Assert.That(moved.Pose.Clip, Is.EqualTo(PoseClip.Run));

        var scoped = Emoting();
        scoped.Scoped = true;
        Step(ref scoped);
        Assert.That(scoped.Pose.Clip, Is.EqualTo(PoseClip.Aim));

        var shot = Emoting();
        Step(ref shot, attack: AttackKind.Shot);
        Assert.That(shot.Pose.Clip, Is.EqualTo(PoseClip.Idle));

        var struck = Emoting();
        Step(ref struck, struck: true);
        Assert.That(struck.Pose.Clip, Is.EqualTo(PoseClip.Strike));
    }

    [Test]
    public void NoEmoteWhileMovingInTheAirOrShooting()
    {
        var running = Standing(new Vector3(0f, 0f, -MovementSettings.WalkSpeed));
        Step(ref running, wantsToMove: true, emote: PoseClip.TPose);
        Assert.That(running.Pose.Clip, Is.EqualTo(PoseClip.Run));

        var flying = Standing(Vector3.Zero);
        Step(ref flying, onGround: false, emote: PoseClip.TPose);
        Assert.That(flying.Pose.Clip, Is.Not.EqualTo(PoseClip.TPose));

        var shooting = Standing(Vector3.Zero);
        Step(ref shooting, attack: AttackKind.Shot, emote: PoseClip.TPose);
        Assert.That(shooting.Pose.Clip, Is.EqualTo(PoseClip.Idle));
    }

    [Test]
    public void TheTPoseKeyPlaysItThroughTheSimulation()
    {
        var world = TestMaps.Floor();
        var state = Settled(world, Vector3.Zero);

        var tick = Run(ref state, world, Input(0, 0, InputButtons.TPose), 10);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.TPose), "holding the key is one press");

        tick = Run(ref state, world, Input(0, 0), 1, tick);
        Run(ref state, world, Input(0, 0, InputButtons.TPose), 1, tick);
        Assert.That(state.Pose.Clip, Is.EqualTo(PoseClip.Idle), "a second press ends it");
    }

    private static PlayerState Emoting()
    {
        var state = Standing(Vector3.Zero);
        Step(ref state, emote: PoseClip.TPose);
        return state;
    }

    private static PlayerState Standing(Vector3 velocity) => new() { Velocity = velocity };

    /// <summary>Ground velocity <paramref name="degrees"/> from the facing (-Z), turned towards +X.</summary>
    private static Vector3 Along(float degrees, float speed)
    {
        var angle = Mathf.DegToRad(degrees);
        return new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle)) * speed;
    }

    private static void Step(
        ref PlayerState state,
        Stance? previousStance = null,
        bool wasReloading = true,
        bool onGround = true,
        bool wantsToMove = false,
        bool struck = false,
        AttackKind attack = AttackKind.None,
        PoseClip emote = PoseClip.Idle)
    {
        var reloading = state.IsReloading && wasReloading;
        attack = struck ? AttackKind.Strike : attack;
        PlayerAnimation.Step(
            ref state, onGround, previousStance ?? state.Stance, reloading, wantsToMove, attack, emote);
    }
}
