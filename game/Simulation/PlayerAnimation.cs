using Game.Combat;
using Game.Movement;

using System;

using Godot;

namespace Game.Simulation;

/// <summary>
/// Which clip a player's body plays and how far through it, one tick at a time, after movement. Hitboxes
/// follow the pose on the server, so it is simulation: the same on every replay, played from the lengths and
/// strides of the player's body (<see cref="PoseBank.For"/>). Walking clips play at the player's speed,
/// backwards when walking backwards; a slide enters and exits; a jump takes off, hangs and lands. Clips of the
/// whole body played once while standing (a reload, stretched to the reload time, a landing, getting up after a
/// respawn) play only while the player stands still: moving cuts them. A dead body
/// plays its death and stays down. A change of clip blends over <see cref="BlendTicks"/>.
/// </summary>
public static class PlayerAnimation
{
    public static readonly int BlendTicks = SimulationRate.ToTicks(0.15);

    /// <summary>Slower than this along the ground counts as standing still.</summary>
    private const float MoveSpeed = 1f;

    public static void Step(ref PlayerState state, bool onGround, Stance previousStance, bool wasReloading)
    {
        var pose = state.Pose;
        if (pose.BlendTicks > 0)
        {
            pose.BlendTicks--;
        }

        // A finished blend forgets its clip, so equal poses compare equal and the snapshot can leave it out.
        if (pose.BlendTicks == 0)
        {
            pose.FromClip = default;
            pose.FromPhase = 0;
        }

        if (state.IsAlive)
        {
            var loop = LoopFor(state, onGround);
            var next = Next(pose.Clip, loop, state, previousStance, wasReloading);
            if (next != pose.Clip)
            {
                Switch(ref pose, next);
            }

            Advance(ref pose, state, loop);
        }
        else if (pose.Clip == PoseClip.Death)
        {
            AdvanceToEnd(ref pose, state);
        }

        state.Pose = pose;
    }

    /// <summary>Clips that loop; the others play once and move on.</summary>
    private static bool IsLoop(PoseClip clip) =>
        clip is PoseClip.Idle or PoseClip.Aim or PoseClip.Run or PoseClip.Sprint or PoseClip.Jump
            or PoseClip.CrouchIdle or PoseClip.CrouchMove or PoseClip.Slide;

    /// <summary>The body falls from whatever it was doing.</summary>
    public static void Die(ref PlayerState state)
    {
        var pose = state.Pose;
        Switch(ref pose, PoseClip.Death);
        state.Pose = pose;
    }

    /// <summary>A new life starts getting up, nothing blended from the last one.</summary>
    public static void Respawn(ref PlayerState state)
    {
        state.Pose = new PlayerPose { Clip = PoseClip.GetUp };
    }

    /// <summary>
    /// The looped clip for the player's movement and stance, holding the weapon; standing still scoped, the aim
    /// pose (the clips are whole-body, so moving or low the movement wins). Sprint is told by speed, past
    /// halfway from walk to sprint speed. Off the ground, the air loop, unless sliding.
    /// </summary>
    private static PoseClip LoopFor(in PlayerState state, bool onGround)
    {
        var speed = PlayerMovement.HorizontalSpeed(state.Velocity);
        var moving = speed > MoveSpeed;
        if (MovementSettings.IsLow(state.Stance))
        {
            return PoseClip.Slide;
        }

        if (!onGround)
        {
            return PoseClip.Jump;
        }

        if (state.Stance == Stance.Crouching)
        {
            return moving ? PoseClip.CrouchMove : PoseClip.CrouchIdle;
        }

        if (moving)
        {
            return speed > (MovementSettings.WalkSpeed + MovementSettings.SprintSpeed) / 2f
                ? PoseClip.Sprint
                : PoseClip.Run;
        }

        return state.Scoped ? PoseClip.Aim : PoseClip.Idle;
    }

    /// <summary>
    /// False while walking or running backwards against the facing, so the legs walk backwards. Low always
    /// plays forwards.
    /// </summary>
    private static bool PlaysForwards(in PlayerState state)
    {
        if (MovementSettings.IsLow(state.Stance))
        {
            return true;
        }

        var yaw = YawAngle.ToRadians(state.Yaw);
        var forward = -state.Velocity.X * MathF.Sin(yaw) - state.Velocity.Z * MathF.Cos(yaw);
        return forward >= -MoveSpeed;
    }

    /// <summary>
    /// Going low enters a slide and getting up exits it; a reload started standing still plays the reload.
    /// Leaving the ground going up takes off (falling off an edge goes straight to the air loop); touching down
    /// standing still lands. A clip played once runs out unless the movement it belongs to ends; then the loop
    /// takes over.
    /// </summary>
    private static PoseClip Next(
        PoseClip current, PoseClip loop, in PlayerState state, Stance previousStance, bool wasReloading)
    {
        var low = MovementSettings.IsLow(state.Stance);
        var wasLow = MovementSettings.IsLow(previousStance);
        if (low && !wasLow)
        {
            return PoseClip.SlideStart;
        }

        if (wasLow && !low)
        {
            return PoseClip.SlideExit;
        }

        if (state.IsReloading && !wasReloading && loop == PoseClip.Idle)
        {
            return PoseClip.Reload;
        }

        var inAir = current is PoseClip.Jump or PoseClip.JumpStart;
        if (loop == PoseClip.Jump && !inAir)
        {
            return state.Velocity.Y > 0f ? PoseClip.JumpStart : PoseClip.Jump;
        }

        if (inAir && loop != PoseClip.Jump)
        {
            return IsStill(loop) ? PoseClip.JumpLand : loop;
        }

        var keepsPlaying = current switch
        {
            PoseClip.SlideStart => low,
            PoseClip.SlideExit => !low && loop != PoseClip.Jump,
            PoseClip.Reload => state.IsReloading && loop == PoseClip.Idle,
            PoseClip.JumpStart => loop == PoseClip.Jump,
            PoseClip.JumpLand or PoseClip.GetUp => IsStill(loop),
            _ => false,
        };
        return keepsPlaying ? current : loop;
    }

    /// <summary>The loops of a player standing on the ground, not moving.</summary>
    private static bool IsStill(PoseClip loop) => loop is PoseClip.Idle or PoseClip.Aim;

    private static void Switch(ref PlayerPose pose, PoseClip next)
    {
        pose.FromClip = pose.Clip;
        pose.FromPhase = pose.Phase;
        pose.BlendTicks = (byte)BlendTicks;
        pose.Clip = next;
        pose.Phase = 0;
    }

    /// <summary>Moves the phase on one tick; a clip played once that runs out hands over to what follows.</summary>
    private static void Advance(ref PlayerPose pose, in PlayerState state, PoseClip loop)
    {
        var steps = (int)MathF.Round(PhaseStepsPerTick(pose.Clip, state));
        if (IsLoop(pose.Clip))
        {
            var forwards = pose.Clip == PoseClip.Jump || PlaysForwards(state);
            pose.Phase = (ushort)(pose.Phase + (forwards ? steps : -steps));
            return;
        }

        var phase = pose.Phase + steps;
        if (phase < PlayerPose.PhaseSteps)
        {
            pose.Phase = (ushort)phase;
            return;
        }

        Switch(ref pose, pose.Clip == PoseClip.SlideStart ? PoseClip.Slide : loop);
    }

    /// <summary>Plays a clip once and holds its last frame.</summary>
    private static void AdvanceToEnd(ref PlayerPose pose, in PlayerState state)
    {
        var steps = (int)MathF.Round(PhaseStepsPerTick(pose.Clip, state));
        pose.Phase = (ushort)Math.Min(pose.Phase + steps, PlayerPose.PhaseSteps - 1);
    }

    /// <summary>
    /// A reload lasts the weapon's reload time; a walking clip plays at the speed that keeps its planted foot
    /// on the ground; the rest at their own speed.
    /// </summary>
    private static float PhaseStepsPerTick(PoseClip clip, in PlayerState state)
    {
        if (clip == PoseClip.Reload)
        {
            return (float)PlayerPose.PhaseSteps / Math.Max(WeaponCatalog.Stats(state.Weapon).ReloadTicks, 1);
        }

        var bank = PoseBank.For(state.Body);
        var rate = bank.Stride(clip)?.RateFor(PlayerMovement.HorizontalSpeed(state.Velocity)) ?? 1f;
        return rate * SimulationRate.TickDt / bank.Length(clip) * PlayerPose.PhaseSteps;
    }
}
