using Game.Physics;
using Game.Simulation;
using Game.Simulation.Packing;

using System;

using Godot;

namespace Game.Movement;

/// <summary>
/// Arena shooter player movement: ground friction and acceleration, air acceleration that rewards
/// strafing, jumps, sprinting, crouching and sliding, sliding along walls and climbing steps, bumping into
/// other players. Pure and allocation-free: the same state, input and scene always give the same
/// next state.
/// </summary>
public static class PlayerMovement
{
    private const int MaxBumps = 4;
    private const int MaxClipPlanes = 5;
    private const float Overclip = 1.001f;

    /// <summary>Leaves the ground when moving away from it faster than 10 units/s.</summary>
    private const float LeaveGroundSpeed = 10f / MovementSettings.UnitsPerMeter;

    private const float StopEpsilon = 1f / 256f;

    /// <summary>A player against the map alone.</summary>
    public static bool Step(ref PlayerState state, in PlayerInput input, IPhysicsWorld world) =>
        Step(ref state, input, new CollisionScene(world, default, state.EntityId));

    /// <summary>One tick. Dead players stay put. True when the player ends it on the ground.</summary>
    public static bool Step(ref PlayerState state, in PlayerInput input, in CollisionScene scene)
    {
        if (!state.IsAlive)
        {
            state.Velocity = Vector3.Zero;
            state.Yaw = input.Yaw;
            state.HeldButtons = input.Buttons;
            return false;
        }

        var dt = SimulationRate.TickDt;
        var start = state.Position;
        var position = state.Position;
        var velocity = state.Velocity;
        var onGround = TryFindGround(scene, state.Stance, position, velocity, out var groundNormal);
        UpdateStance(ref state, input, scene, onGround, ref velocity);
        if (onGround && input.Jump && !state.JumpHeld)
        {
            velocity.Y = MovementSettings.JumpSpeed;
            onGround = false;
            if (state.Stance == Stance.Sliding)
            {
                EndSlide(ref state, input.Tick);
                Rise(ref state, input, scene);
            }
        }

        var wishDirection = WishDirection(input, MoveSpeed(input, onGround), out var wishSpeed);
        if (onGround && state.Stance == Stance.Sliding)
        {
            var friction = SlideFriction(state, input.Tick, velocity, groundNormal);
            velocity = SlideGroundMove(velocity, groundNormal, friction, Axis(input.Right), dt);
        }
        else if (onGround)
        {
            velocity = GroundMove(state.Stance, velocity, groundNormal, wishDirection, wishSpeed, dt);
        }
        else
        {
            velocity = AirAccelerate(velocity, wishDirection, wishSpeed, dt);
            velocity.Y -= MovementSettings.Gravity * dt;
        }

        velocity = CapSpeed(velocity);
        var hull = MovementSettings.HullOf(state.Stance);
        StepSlideMove(scene, hull, ref position, ref velocity, onGround, dt);
        if (onGround)
        {
            StickToGround(scene, hull, ref position, ref velocity);
        }

        state.Position = position;
        state.Velocity = velocity;
        state.Yaw = input.Yaw;
        state.HeldButtons = input.Buttons;
        state.SlideReadyTick = state.SlideReadyTick <= input.Tick ? 0 : state.SlideReadyTick;
        state.SlideEasyUntilTick = state.SlideEasyUntilTick <= input.Tick ? 0 : state.SlideEasyUntilTick;
        state.SlideTapUntilTick = state.SlideTapUntilTick <= input.Tick ? 0 : state.SlideTapUntilTick;
        state.CrouchOwedUntilTick = state.CrouchOwedUntilTick <= input.Tick ? 0 : state.CrouchOwedUntilTick;
        StateQuantization.Snap(ref state);
        state.Position = KeepOutOfGeometry(scene, hull, state.Position, position, start);
        return onGround;
    }

    /// <summary>
    /// Sprint let go and pressed again quickly: slide when fast on the ground and the slide cooldown is over.
    /// Crouch held: crouch, never slide. A slide ends when slow, airborne or Sprint is let go, into a crouch
    /// where one fits, else a crawl. Each taller hull needs room for it.
    /// </summary>
    private static void UpdateStance(
        ref PlayerState state,
        in PlayerInput input,
        in CollisionScene scene,
        bool onGround,
        ref Vector3 velocity)
    {
        var crouch = input.Has(InputButtons.Crouch);
        var speed = HorizontalSpeed(velocity);
        var sprintGone = !input.Has(InputButtons.Sprint);
        if (state.Stance == Stance.Sliding && (!onGround || sprintGone || speed < MovementSettings.SlideEndSpeed))
        {
            EndSlide(ref state, input.Tick);
        }

        var fromStanding = state.Stance == Stance.Standing;
        if (TakeSlideTap(ref state, input) && onGround && CanStartSlide(state, input.Tick, speed))
        {
            StartSlide(ref state, ref velocity, speed, input.Tick);
        }
        else if (crouch && fromStanding && TryPayCrouch(ref state, input.Tick))
        {
            state.Stance = Stance.Crouching;
        }

        Rise(ref state, input, scene);
    }

    /// <summary>
    /// Pays <see cref="MovementSettings.CrouchCostTicks"/> for a drop from standing, unless that would owe more
    /// than <see cref="MovementSettings.CrouchCostLimitTicks"/>: then the crouch is refused for now.
    /// </summary>
    private static bool TryPayCrouch(ref PlayerState state, long tick)
    {
        var owedUntil = Math.Max(state.CrouchOwedUntilTick, tick) + MovementSettings.CrouchCostTicks;
        if (owedUntil - tick > MovementSettings.CrouchCostLimitTicks)
        {
            return false;
        }

        state.CrouchOwedUntilTick = owedUntil;
        return true;
    }

    /// <summary>
    /// While sliding, <paramref name="yaw"/> kept within <see cref="MovementSettings.SlideLookLimit"/> of where
    /// the slide goes; otherwise as it is. The server applies it to every input; the client to its view.
    /// </summary>
    public static ushort LimitYaw(in PlayerState state, ushort yaw)
    {
        var velocity = state.Velocity;
        if (state.Stance != Stance.Sliding || HorizontalSpeed(velocity) < StopEpsilon)
        {
            return yaw;
        }

        var heading = YawAngle.Toward(velocity);
        return YawAngle.ClampAround(yaw, heading, MovementSettings.SlideLookLimit);
    }

    /// <summary>Share of the slide cooldown still to wait at <paramref name="tick"/>: 1 just ended, 0 ready.</summary>
    public static float SlideCooldownLeft(in PlayerState state, long tick)
    {
        if (state.SlideReadyTick <= tick || MovementSettings.SlideCooldownTicks == 0)
        {
            return 0f;
        }

        return Math.Min(1f, (float)(state.SlideReadyTick - tick) / MovementSettings.SlideCooldownTicks);
    }

    /// <summary>
    /// Opens the slide window when Sprint is let go while sprinting; true for a Sprint press inside the window,
    /// which closes it.
    /// </summary>
    private static bool TakeSlideTap(ref PlayerState state, in PlayerInput input)
    {
        var wasHeld = (state.HeldButtons & InputButtons.Sprint) != 0;
        var held = input.Has(InputButtons.Sprint);
        if (held && !wasHeld && state.SlideTapUntilTick > input.Tick)
        {
            state.SlideTapUntilTick = 0;
            return true;
        }

        if (wasHeld && !held && state.Stance == Stance.Standing && IsMoving(input))
        {
            state.SlideTapUntilTick = input.Tick + MovementSettings.SlideTapWindowTicks;
        }

        return false;
    }

    /// <summary>A move key is held.</summary>
    public static bool IsMoving(in PlayerInput input) => input.Forward != 0 || input.Right != 0;

    /// <summary>Sprint speed on the ground while Sprint is held, else walk speed, in the air too.</summary>
    private static float MoveSpeed(in PlayerInput input, bool onGround) =>
        onGround && input.Has(InputButtons.Sprint) ? MovementSettings.SprintSpeed : MovementSettings.WalkSpeed;

    private static bool CanStartSlide(in PlayerState state, long tick, float speed) =>
        state.Stance != Stance.Sliding && state.SlideReadyTick <= tick && speed >= MovementSettings.SlideStartSpeed;

    private static void StartSlide(ref PlayerState state, ref Vector3 velocity, float speed, long tick)
    {
        state.Stance = Stance.Sliding;
        state.SlideEasyUntilTick = tick + MovementSettings.SlideEasyTicks;
        var direction = new Vector3(velocity.X, 0f, velocity.Z) / speed;
        velocity += direction * MovementSettings.SlideBoost;
    }

    /// <summary>The next slide waits <see cref="MovementSettings.SlideCooldownTicks"/> from here.</summary>
    private static void EndSlide(ref PlayerState state, long tick)
    {
        state.Stance = Stance.Crawling;
        state.SlideReadyTick = tick + MovementSettings.SlideCooldownTicks;
        state.SlideEasyUntilTick = 0;
    }

    /// <summary>A crawl rises to a crouch where one fits; a released crouch stands where standing fits.</summary>
    private static void Rise(ref PlayerState state, in PlayerInput input, in CollisionScene scene)
    {
        if (state.Stance == Stance.Crawling && Fits(scene, MovementSettings.CrouchHull, state.Position))
        {
            state.Stance = Stance.Crouching;
        }

        var crouch = input.Has(InputButtons.Crouch);
        if (state.Stance == Stance.Crouching && !crouch && Fits(scene, MovementSettings.Hull, state.Position))
        {
            state.Stance = Stance.Standing;
        }
    }

    /// <summary>Whether <paramref name="hull"/> fits with feet at <paramref name="feet"/>: one overlap query.</summary>
    private static bool Fits(in CollisionScene scene, in ShapeDescription hull, Vector3 feet)
    {
        return !scene.Overlaps(hull, HullCenter(hull, feet));
    }

    private static Vector3 GroundMove(
        Stance stance,
        Vector3 velocity,
        Vector3 groundNormal,
        Vector3 wishDirection,
        float wishSpeed,
        float dt)
    {
        velocity = ApplyFriction(velocity, MovementSettings.Friction, dt);
        if (stance != Stance.Standing)
        {
            wishSpeed = MathF.Min(wishSpeed, MovementSettings.CrouchSpeed);
        }

        velocity = Accelerate(velocity, wishDirection, wishSpeed, MovementSettings.GroundAcceleration, dt);
        return AlongGround(velocity, groundNormal);
    }

    /// <summary>
    /// As in Apex: a slide keeps its line whatever the view does. Moving keys add no speed, so friction always
    /// ends it; strafing only turns it, by <see cref="MovementSettings.SlideTurnRate"/> at most. A slope pulls.
    /// </summary>
    private static Vector3 SlideGroundMove(
        Vector3 velocity,
        Vector3 groundNormal,
        float friction,
        float steer,
        float dt)
    {
        velocity = ApplyFriction(velocity, friction, dt);
        velocity += DownSlope(groundNormal) * dt;
        velocity = Turn(velocity, Mathf.DegToRad(MovementSettings.SlideTurnRate) * steer * dt);
        return AlongGround(velocity, groundNormal);
    }

    /// <summary>Low early in a slide and while going downhill, higher once its easy part is over.</summary>
    private static float SlideFriction(in PlayerState state, long tick, Vector3 velocity, Vector3 groundNormal)
    {
        var easy = state.SlideEasyUntilTick > tick || DownSlope(groundNormal).Dot(velocity) > 0f;
        var scale = easy
            ? MovementSettings.SlideFrictionScale
            : MovementSettings.SlideLateFrictionScale;
        return MovementSettings.Friction * scale;
    }

    /// <summary>Turns the horizontal velocity right by <paramref name="angle"/> radians, left when negative.</summary>
    private static Vector3 Turn(Vector3 velocity, float angle)
    {
        if (angle == 0f)
        {
            return velocity;
        }

        // Right of a heading (x, z) is (-z, x): yaw 0 faces -Z with +X to the right.
        var (sin, cos) = MathF.SinCos(angle);
        return new Vector3(
            velocity.X * cos - velocity.Z * sin,
            velocity.Y,
            velocity.Z * cos + velocity.X * sin);
    }

    /// <summary>Gravity along the ground plane: zero on flat ground, pulls a slide down a slope.</summary>
    private static Vector3 DownSlope(Vector3 groundNormal)
    {
        var gravity = new Vector3(0f, -MovementSettings.Gravity, 0f);
        return gravity - groundNormal * gravity.Dot(groundNormal);
    }

    /// <summary>
    /// Snapping to the network grid can round a hull that ended just short of a wall into it, and a
    /// hull inside a solid ignores it. Then snap towards where the tick started instead, back along
    /// the path just moved; if even that overlaps, stay at the start, which was clear. Only the map:
    /// player hulls are exact boxes and the skin is wider than half a snap step, so snapping never
    /// enters one, and a player who starts inside another must be free to walk out. Not moved at all (standing
    /// still), the start is where it ends up anyway: no query.
    /// </summary>
    private static Vector3 KeepOutOfGeometry(
        in CollisionScene scene,
        in ShapeDescription hull,
        Vector3 snapped,
        Vector3 exact,
        Vector3 start)
    {
        if (snapped == start)
        {
            return start;
        }

        if (!scene.OverlapsMap(hull, HullCenter(hull, snapped)))
        {
            return snapped;
        }

        var retreated = StateQuantization.SnapPositionToward(exact, start);
        return scene.OverlapsMap(hull, HullCenter(hull, retreated)) ? start : retreated;
    }

    /// <summary>Walkable ground just below the feet, unless moving away from it.</summary>
    public static bool TryFindGround(IPhysicsWorld world, Vector3 position, Vector3 velocity, out Vector3 normal)
    {
        return TryFindGround(
            new CollisionScene(world, default, 0), Stance.Standing, position, velocity, out normal);
    }

    /// <summary>
    /// Walkable ground, map or another player's head, just below the feet, unless moving away from it.
    /// </summary>
    public static bool TryFindGround(
        in CollisionScene scene,
        Stance stance,
        Vector3 position,
        Vector3 velocity,
        out Vector3 normal)
    {
        normal = Vector3.Up;
        var hull = MovementSettings.HullOf(stance);
        if (!CastHull(scene, hull, position, new Vector3(0f, -MovementSettings.GroundProbe, 0f), out var hit)
            || hit.Normal.Y < MovementSettings.MinWalkNormalY
            || velocity.Dot(hit.Normal) > LeaveGroundSpeed)
        {
            return false;
        }

        normal = hit.Normal;
        return true;
    }

    private static Vector3 WishDirection(in PlayerInput input, float moveSpeed, out float wishSpeed)
    {
        var (sin, cos) = MathF.SinCos(YawAngle.ToRadians(input.Yaw));
        var forward = new Vector3(-sin, 0f, -cos);
        var right = new Vector3(cos, 0f, -sin);
        var wish = forward * Axis(input.Forward) + right * Axis(input.Right);
        var length = wish.Length();
        if (length < StopEpsilon)
        {
            wishSpeed = 0f;
            return Vector3.Zero;
        }

        wishSpeed = moveSpeed * MathF.Min(length, 1f);
        return wish / length;
    }

    private static float Axis(sbyte value) =>
        Math.Max(value, (sbyte)-PlayerInput.AxisMax) / (float)PlayerInput.AxisMax;

    private static Vector3 ApplyFriction(Vector3 velocity, float friction, float dt)
    {
        var speed = velocity.Length();
        if (speed < StopEpsilon)
        {
            return Vector3.Zero;
        }

        var control = MathF.Max(speed, MovementSettings.StopSpeed);
        var drop = control * friction * dt;
        return velocity * (MathF.Max(speed - drop, 0f) / speed);
    }

    /// <summary>Adds speed only up to the wish speed along the wish direction.</summary>
    private static Vector3 Accelerate(Vector3 velocity, Vector3 wishDirection, float wishSpeed, float accel, float dt)
    {
        var addSpeed = wishSpeed - velocity.Dot(wishDirection);
        if (addSpeed <= 0f)
        {
            return velocity;
        }

        var accelSpeed = MathF.Min(accel * dt * wishSpeed, addSpeed);
        return velocity + wishDirection * accelSpeed;
    }

    /// <summary>
    /// Half-Life air acceleration: the rate scales with the full wish speed, but speed along the wish direction
    /// is only added up to <see cref="MovementSettings.AirSpeedCap"/>, so turning while strafing gains speed.
    /// </summary>
    private static Vector3 AirAccelerate(Vector3 velocity, Vector3 wishDirection, float wishSpeed, float dt)
    {
        var addSpeed = MathF.Min(wishSpeed, MovementSettings.AirSpeedCap) - velocity.Dot(wishDirection);
        if (addSpeed <= 0f)
        {
            return velocity;
        }

        var accelSpeed = MathF.Min(MovementSettings.AirAcceleration * dt * wishSpeed, addSpeed);
        return velocity + wishDirection * accelSpeed;
    }

    /// <summary>Turns the velocity along the ground plane, keeping its speed, so ramps do not slow walking.</summary>
    private static Vector3 AlongGround(Vector3 velocity, Vector3 groundNormal)
    {
        var speed = velocity.Length();
        var clipped = Clip(velocity, groundNormal);
        var length = clipped.Length();
        return length < StopEpsilon ? Vector3.Zero : clipped * (speed / length);
    }

    private static Vector3 CapSpeed(Vector3 velocity)
    {
        var speed = velocity.Length();
        return speed > MovementSettings.MaxSpeed ? velocity * (MovementSettings.MaxSpeed / speed) : velocity;
    }

    /// <summary>
    /// Slides; if that was blocked on the ground, also tries the move a step higher and keeps the farther.
    /// </summary>
    private static void StepSlideMove(
        in CollisionScene scene,
        in ShapeDescription hull,
        ref Vector3 position,
        ref Vector3 velocity,
        bool onGround,
        float dt)
    {
        var start = position;
        var startVelocity = velocity;
        if (!SlideMove(scene, hull, ref position, ref velocity, dt) || !onGround)
        {
            return;
        }

        var lift = MovementSettings.StepHeight;
        if (CastHull(scene, hull, start, new Vector3(0f, lift, 0f), out var ceiling))
        {
            lift = ceiling.Fraction * lift - MovementSettings.SkinWidth;
        }

        if (lift <= MovementSettings.SkinWidth)
        {
            return;
        }

        var stepped = start + new Vector3(0f, lift, 0f);
        var steppedVelocity = startVelocity;
        SlideMove(scene, hull, ref stepped, ref steppedVelocity, dt);
        if (!TryLand(scene, hull, ref stepped, lift) || HorizontalDistanceSquared(start, stepped)
            <= HorizontalDistanceSquared(start, position))
        {
            return;
        }

        position = stepped;
        velocity = steppedVelocity;
    }

    /// <summary>Puts the stepped hull back down; fails if it would land on something too steep.</summary>
    private static bool TryLand(in CollisionScene scene, in ShapeDescription hull, ref Vector3 position, float depth)
    {
        return !MoveHull(scene, hull, ref position, new Vector3(0f, -depth, 0f), out var hit, out _)
            || hit.Normal.Y >= MovementSettings.MinWalkNormalY;
    }

    /// <summary>Keeps a walking player on the ground going down ramps and stairs instead of flying off.</summary>
    private static void StickToGround(
        in CollisionScene scene,
        in ShapeDescription hull,
        ref Vector3 position,
        ref Vector3 velocity)
    {
        var probe = new Vector3(0f, -MovementSettings.StepHeight, 0f);
        if (!CastHull(scene, hull, position, probe, out var hit) || hit.Normal.Y < MovementSettings.MinWalkNormalY)
        {
            return;
        }

        position += probe * hit.Fraction + hit.Normal * MovementSettings.SkinWidth;
        if (velocity.Dot(hit.Normal) < 0f)
        {
            velocity = Clip(velocity, hit.Normal);
        }
    }

    /// <summary>
    /// Moves for <paramref name="time"/>, clipping velocity against what it hits. True if anything was hit.
    /// </summary>
    private static bool SlideMove(
        in CollisionScene scene,
        in ShapeDescription hull,
        ref Vector3 position,
        ref Vector3 velocity,
        float time)
    {
        Span<Vector3> planes = stackalloc Vector3[MaxClipPlanes];
        var planeCount = 0;
        var blocked = false;
        for (var bump = 0; bump < MaxBumps && time > 0f; bump++)
        {
            var motion = velocity * time;
            if (motion.LengthSquared() < StopEpsilon * StopEpsilon * time * time)
            {
                break;
            }

            if (!MoveHull(scene, hull, ref position, motion, out var hit, out var traveled))
            {
                break;
            }

            blocked = true;
            time -= time * traveled;
            if (planeCount == MaxClipPlanes)
            {
                velocity = Vector3.Zero;
                break;
            }

            planes[planeCount++] = hit.Normal;
            velocity = ClipAgainstPlanes(velocity, planes[..planeCount]);
        }

        return blocked;
    }

    /// <summary>Slides along the first plane hit, along the crease of two, stop at three.</summary>
    private static Vector3 ClipAgainstPlanes(Vector3 velocity, ReadOnlySpan<Vector3> planes)
    {
        for (var i = 0; i < planes.Length; i++)
        {
            if (velocity.Dot(planes[i]) >= 0f)
            {
                continue;
            }

            var clipped = Clip(velocity, planes[i]);
            for (var j = 0; j < planes.Length; j++)
            {
                if (j == i || clipped.Dot(planes[j]) >= 0f)
                {
                    continue;
                }

                clipped = Clip(clipped, planes[j]);
                if (clipped.Dot(planes[i]) >= 0f)
                {
                    continue;
                }

                clipped = AlongCrease(velocity, planes[i], planes[j]);
                if (IntoAnyOther(clipped, planes, i, j))
                {
                    return Vector3.Zero;
                }
            }

            return clipped;
        }

        return velocity;
    }

    /// <summary>Moves the hull; on a hit stops at it and steps back off it by the skin width.</summary>
    private static bool MoveHull(
        in CollisionScene scene,
        in ShapeDescription hull,
        ref Vector3 feet,
        Vector3 motion,
        out PhysicsHit hit,
        out float traveled)
    {
        if (!CastHull(scene, hull, feet, motion, out hit))
        {
            feet += motion;
            traveled = 1f;
            return false;
        }

        feet += motion * hit.Fraction + hit.Normal * MovementSettings.SkinWidth;
        traveled = hit.Fraction;
        return true;
    }

    private static Vector3 AlongCrease(Vector3 velocity, Vector3 first, Vector3 second)
    {
        var crease = first.Cross(second);
        var length = crease.Length();
        if (length < StopEpsilon)
        {
            return Vector3.Zero;
        }

        crease /= length;
        return crease * crease.Dot(velocity);
    }

    private static bool IntoAnyOther(Vector3 velocity, ReadOnlySpan<Vector3> planes, int first, int second)
    {
        for (var k = 0; k < planes.Length; k++)
        {
            if (k != first && k != second && velocity.Dot(planes[k]) < 0f)
            {
                return true;
            }
        }

        return false;
    }

    private static Vector3 Clip(Vector3 velocity, Vector3 normal)
    {
        var into = velocity.Dot(normal);
        into = into < 0f ? into * Overclip : into / Overclip;
        return velocity - normal * into;
    }

    private static bool CastHull(
        in CollisionScene scene,
        in ShapeDescription hull,
        Vector3 feet,
        Vector3 motion,
        out PhysicsHit hit)
    {
        return scene.Cast(hull, HullCenter(hull, feet), motion, out hit);
    }

    private static Vector3 HullCenter(in ShapeDescription hull, Vector3 feet) =>
        feet + new Vector3(0f, hull.HalfExtents.Y, 0f);

    /// <summary>Speed along the ground, ignoring the vertical part.</summary>
    public static float HorizontalSpeed(Vector3 velocity) =>
        MathF.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);

    private static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
    {
        var dx = a.X - b.X;
        var dz = a.Z - b.Z;
        return dx * dx + dz * dz;
    }
}
