using System;

using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation.Packing;

using Godot;

namespace Game.Simulation.Poses;

/// <summary>
/// Which clip a player's body plays and how far through it, one tick at a time, after movement. Hitboxes
/// follow the pose on the server, so it is simulation: the same on every replay, played from the lengths and
/// strides of the shared body (<see cref="PoseBank.Current"/>). Walking clips play at the player's speed,
/// backwards when walking backwards; a slide enters and exits; a jump takes off, hangs and lands. Clips of the
/// whole body played once while standing (a reload, stretched to the reload time, a landing, getting up after a
/// respawn) play only while the player stands still: moving cuts them. A dead body
/// plays its death and stays down. A change of clip blends over <see cref="BlendTicks"/>. The walking loops
/// do not cut each other: changing direction keeps walking while a move key is held, and a change between
/// walking loops keeps the stride. An emote (<see cref="Emotes"/>) starts only standing still and holds until the
/// player does anything else.
/// </summary>
public static class PlayerAnimation
{
    public static readonly int BlendTicks = SimulationRate.ToTicks(0.15);

    /// <summary>Slower than this along the ground counts as standing still, unless a move key is held.</summary>
    private const float MoveSpeed = 1f;

    /// <summary>The cosine of the angle from the facing past which the legs walk backwards.</summary>
    private static readonly float BackwardsCos = MathF.Cos(Mathf.DegToRad(110f));

    /// <param name="wantsToMove">
    /// A move key is held: a walking loop keeps playing through a change of direction.
    /// </param>
    /// <param name="attack">
    /// This tick's attack: a strike's clip plays once from the start, whatever else; any attack ends an emote.
    /// </param>
    /// <param name="emote">The emote whose key was newly pressed (<see cref="Emotes.Pressed"/>), else idle.</param>
    public static void Step(
        ref PlayerState state,
        bool onGround,
        Stance previousStance,
        bool wasReloading,
        bool wantsToMove,
        AttackKind attack,
        PoseClip emote = PoseClip.Idle)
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
            var struck = attack == AttackKind.Strike;
            var next = struck ? PoseClip.Strike : Next(pose.Clip, loop, state, previousStance, wasReloading);
            if ((!struck && Emotes.IsEmote(emote)) || (attack != AttackKind.None && Emotes.IsEmote(next)))
            {
                next = Emoted(pose.Clip, next, loop, state, emote, attack);
            }

            if (next != pose.Clip || struck)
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
        clip is PoseClip.Idle or PoseClip.Aim or PoseClip.Run or PoseClip.Jump
            or PoseClip.CrouchIdle or PoseClip.CrouchMove or PoseClip.Slide || Emotes.IsEmote(clip);

    /// <summary>
    /// After an emote's key or an attack: an attack ends the emote; a press of the emote playing ends it, of
    /// another starts that one if the player may emote. Otherwise <paramref name="next"/> stands.
    /// </summary>
    private static PoseClip Emoted(
        PoseClip current, PoseClip next, PoseClip loop, in PlayerState state, PoseClip emote, AttackKind attack)
    {
        if (attack != AttackKind.None || emote == current)
        {
            return Emotes.IsEmote(next) ? loop : next;
        }

        return CanEmote(loop, state) ? emote : next;
    }

    /// <summary>Standing still on the ground at the hip, reloading nothing: the only time an emote plays.</summary>
    private static bool CanEmote(PoseClip loop, in PlayerState state) => loop == PoseClip.Idle && !state.IsReloading;

    /// <summary>The loops whose legs walk: they hand over to each other in step.</summary>
    private static bool IsWalking(PoseClip clip) => clip is PoseClip.Run or PoseClip.CrouchMove;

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
    /// pose (the clips are whole-body, so moving or low the movement wins). A walking loop keeps playing while
    /// a move key is held, through the stop of a change of direction. Off the ground, the air loop, unless
    /// sliding.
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
            return PoseClip.Run;
        }

        return state.Scoped ? PoseClip.Aim : PoseClip.Idle;
    }

    /// <summary>
    /// False while walking or running backwards against the facing, so the legs walk backwards. Low always
    /// plays forwards.
    /// </summary>
    private static bool PlaysForwards(in PlayerState state) =>
        MovementSettings.IsLow(state.Stance) || !IsBackwards(state);

    /// <summary>Moving further from the facing than <see cref="BackwardsCos"/>.</summary>
    private static bool IsBackwards(in PlayerState state)
    {
        var yaw = YawAngle.ToRadians(state.Yaw);
        var forward = -state.Velocity.X * MathF.Sin(yaw) - state.Velocity.Z * MathF.Cos(yaw);
        return forward < BackwardsCos * PlayerMovement.HorizontalSpeed(state.Velocity);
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
            _ => Emotes.IsEmote(current) && CanEmote(loop, state),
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
    private static void Switch(ref PlayerPose pose, PoseClip next)
    {
        var phase = IsWalking(pose.Clip) && IsWalking(next) ? InStep(pose.Clip, pose.Phase, next) : (ushort)0;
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
    private static ushort InStep(PoseClip from, ushort phase, PoseClip to)
    {
        var bank = PoseBank.Current;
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

        var bank = PoseBank.Current;
        var rate = bank.Stride(clip)?.RateFor(PlayerMovement.HorizontalSpeed(state.Velocity)) ?? 1f;
        return rate * SimulationRate.TickDt / bank.Length(clip) * PlayerPose.PhaseSteps;
    }
}
