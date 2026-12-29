using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation.Packing;

using System;

using Godot;

namespace Game.Simulation.Poses;

/// <summary>
/// Which clip a player's body plays and how far through it, one tick at a time, after movement. Hitboxes
/// follow the pose on the server, so it is simulation: the same on every replay, played from the lengths and
/// strides of the player's body (<see cref="PoseBank.For"/>). Walking clips play at the player's speed,
/// backwards when walking backwards; a slide enters and exits; a jump takes off, hangs and lands. Clips of the
/// whole body played once while standing (a reload, stretched to the reload time, a landing, getting up after a
/// respawn) play only while the player stands still: moving cuts them. A dead body
/// plays its death and stays down. A change of clip blends over <see cref="BlendTicks"/>. The walking loops
/// do not cut each other: changing direction keeps walking while a move key is held, sprint and backwards
/// have a margin before they let go, and a change between walking loops keeps the stride.
/// </summary>
public static class PlayerAnimation
{
    public static readonly int BlendTicks = SimulationRate.ToTicks(0.15);

    /// <summary>Slower than this along the ground counts as standing still, unless a move key is held.</summary>
    private const float MoveSpeed = 1f;

    /// <summary>The cosine of the angle from the facing past which the legs walk backwards.</summary>
    private static readonly float BackwardsCos = MathF.Cos(Mathf.DegToRad(110f));

    /// <summary>The same for a sprint already playing: it keeps on until the movement turns this far.</summary>
    private static readonly float SprintKeptCos = MathF.Cos(Mathf.DegToRad(135f));

    /// <summary>
    /// A sprint starts past this part of the way from walk to sprint speed, and once playing keeps on down to
    /// <see cref="SprintKeptShare"/>, so speed wobbling at the line does not swap clips.
    /// </summary>
    private const float SprintStartShare = 0.5f;
    private const float SprintKeptShare = 0.2f;

    /// <param name="wantsToMove">
    /// A move key is held: a walking loop keeps playing through a change of direction.
    /// </param>
    /// <param name="struck">This tick's attack was a strike: its clip plays once from the start, whatever else.</param>
    public static void Step(
        ref PlayerState state,
        bool onGround,
        Stance previousStance,
        bool wasReloading,
        bool wantsToMove,
        bool struck)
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
            var loop = LoopFor(state, onGround, pose.Clip, wantsToMove);
            var next = struck ? PoseClip.Strike : Next(pose.Clip, loop, state, previousStance, wasReloading);
            if (next != pose.Clip || struck)
            {
                Switch(ref pose, next, state.Body);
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

    /// <summary>The loops whose legs walk: they hand over to each other in step.</summary>
    private static bool IsWalking(PoseClip clip) => clip is PoseClip.Run or PoseClip.Sprint or PoseClip.CrouchMove;

    /// <summary>The body falls from whatever it was doing.</summary>
    public static void Die(ref PlayerState state)
    {
        var pose = state.Pose;
        Switch(ref pose, PoseClip.Death, state.Body);
        state.Pose = pose;
    }

    /// <summary>A new life starts getting up, nothing blended from the last one.</summary>
    public static void Respawn(ref PlayerState state)
    {
        state.Pose = new PlayerPose { Clip = PoseClip.GetUp };
    }

    /// <summary>
    /// The looped clip for the player's movement and stance, holding the weapon; standing still scoped, the aim
    /// pose (the clips are whole-body, so moving or low the movement wins). A walking loop keeps playing while
    /// a move key is held, through the stop of a change of direction. Sprint is told by speed and only
    /// forwards, with a margin once it plays (<see cref="SprintStartShare"/>, <see cref="SprintKeptCos"/>). Off
    /// the ground, the air loop, unless sliding.
    /// </summary>
    private static PoseClip LoopFor(in PlayerState state, bool onGround, PoseClip current, bool wantsToMove)
    {
        var speed = PlayerMovement.HorizontalSpeed(state.Velocity);
        var moving = speed > MoveSpeed || (wantsToMove && IsWalking(current));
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
            var kept = current == PoseClip.Sprint;
            var share = kept ? SprintKeptShare : SprintStartShare;
            var sprintFrom = Mathf.Lerp(MovementSettings.WalkSpeed, MovementSettings.SprintSpeed, share);
            var sprinting = speed > sprintFrom && !IsBackwards(state, kept ? SprintKeptCos : BackwardsCos);
            return sprinting ? PoseClip.Sprint : PoseClip.Run;
        }

        return state.Scoped ? PoseClip.Aim : PoseClip.Idle;
    }

    /// <summary>
    /// False while walking or running backwards against the facing, so the legs walk backwards. Low always
    /// plays forwards.
    /// </summary>
    private static bool PlaysForwards(in PlayerState state) =>
        MovementSettings.IsLow(state.Stance) || !IsBackwards(state, BackwardsCos);

    /// <summary>
    /// Moving further from the facing than the angle whose cosine is <paramref name="limitCos"/>. Sprinting
    /// backwards runs the upright jog backwards: the sprint leans forward.
    /// </summary>
    private static bool IsBackwards(in PlayerState state, float limitCos)
    {
        var yaw = YawAngle.ToRadians(state.Yaw);
        var forward = -state.Velocity.X * MathF.Sin(yaw) - state.Velocity.Z * MathF.Cos(yaw);
        return forward < limitCos * PlayerMovement.HorizontalSpeed(state.Velocity);
    }

    /// <summary>
    /// A strike plays to its end, through any movement. Going low enters a slide and getting up exits it; a reload
    /// started standing still plays the reload.
    /// Leaving the ground going up takes off (falling off an edge goes straight to the air loop); touching down
    /// standing still lands. A clip played once runs out unless the movement it belongs to ends; then the loop
    /// takes over.
    /// </summary>
    private static PoseClip Next(
        PoseClip current, PoseClip loop, in PlayerState state, Stance previousStance, bool wasReloading)
    {
        if (current == PoseClip.Strike)
        {
            return current;
        }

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

    /// <summary>
    /// Blends from the clip that shows more: a change in the middle of a blend keeps the older clip while it
    /// still outweighs the newer, so the body does not jump. Between walking loops the stride goes on, the
    /// left foot's touchdowns lined up (<see cref="ClipStride.LeftDownFraction"/>); other clips start over.
    /// </summary>
    private static void Switch(ref PlayerPose pose, PoseClip next, BodyId body)
    {
        var phase = IsWalking(pose.Clip) && IsWalking(next) ? InStep(pose.Clip, pose.Phase, next, body) : (ushort)0;
        if (pose.BlendTicks == 0 || pose.FromWeight <= 0.5f)
        {
            pose.FromClip = pose.Clip;
            pose.FromPhase = pose.Phase;
            pose.BlendTicks = (byte)BlendTicks;
        }

        pose.Clip = next;
        pose.Phase = phase;
    }

    /// <summary>
    /// The phase of <paramref name="to"/> at the same point of the stride as <paramref name="from"/>.
    /// </summary>
    private static ushort InStep(PoseClip from, ushort phase, PoseClip to, BodyId body)
    {
        var bank = PoseBank.For(body);
        var shift = (bank.Stride(to)?.LeftDownFraction ?? 0f) - (bank.Stride(from)?.LeftDownFraction ?? 0f);
        return (ushort)(phase + (int)MathF.Round(shift * PlayerPose.PhaseSteps));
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

        Switch(ref pose, pose.Clip == PoseClip.SlideStart ? PoseClip.Slide : loop, state.Body);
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
