using Game.Simulation;
using Game.Simulation.Packing;
using Game.Simulation.Poses;

using System;

using Godot;

namespace Game.Combat.Hits;

/// <summary>
/// A player's hitbox: capsules on the bones of the player's body, in the pose its clips put it in (<see
/// cref="PoseBank"/>), turned with the player. The body is drawn from the same pose, so a shot hits what is seen. Plain
/// math, the same on every replay: a box around the pose first, so a miss costs one test.
/// </summary>
public static class Hitboxes
{
    /// <summary>
    /// The first body part a shot from <paramref name="from"/> along <paramref name="motion"/> enters, and at
    /// what <paramref name="fraction"/> of the motion; false if it misses every part. A shot
    /// <paramref name="bulletRadius"/> thick hits a part it passes that close to.
    /// </summary>
    public static bool TryHit(
        in PlayerState target,
        Vector3 from,
        Vector3 motion,
        float bulletRadius,
        out BodyPart part,
        out float fraction)
    {
        Span<Vector3> ends = stackalloc Vector3[PoseBank.For(target.Body).CapsuleCount * 2];
        var posed = false;
        return TryHit(target, from, motion, bulletRadius, ends, ref posed, out part, out fraction);
    }

    /// <summary>
    /// The same, with the capsules' ends in the body's own space kept in <paramref name="ends"/>: worked out only
    /// once the shot comes within the pose's box, unless <paramref name="posed"/> says they already are.
    /// </summary>
    public static bool TryHit(
        in PlayerState target,
        Vector3 from,
        Vector3 motion,
        float bulletRadius,
        Span<Vector3> ends,
        ref bool posed,
        out BodyPart part,
        out float fraction)
    {
        var bank = PoseBank.For(target.Body);
        var pose = target.Pose;
        var (sin, cos) = MathF.SinCos(-YawAngle.ToRadians(target.Yaw));
        var localFrom = TurnAboutUp(from - target.Position, sin, cos);
        var localMotion = TurnAboutUp(motion, sin, cos);
        part = BodyPart.Chest;
        fraction = float.MaxValue;
        bank.Bounds(pose, out var min, out var max);
        var grow = Vector3.One * bulletRadius;
        if (!AttackResolver.TryEnter(min - grow, max + grow, localFrom, localMotion, out _))
        {
            return false;
        }

        if (!posed)
        {
            bank.Ends(pose, ends);
            posed = true;
        }

        for (var i = 0; i < bank.CapsuleCount; i++)
        {
            if (TryEnterCapsule(
                    ends[i * 2], ends[i * 2 + 1], bank.Radius(i) + bulletRadius, localFrom, localMotion, out var enter)
                && enter < fraction)
            {
                part = bank.Part(i);
                fraction = enter;
            }
        }

        return fraction <= 1f;
    }

    /// <summary><paramref name="vector"/> turned about +Y by the angle whose sine and cosine are given.</summary>
    private static Vector3 TurnAboutUp(Vector3 vector, float sin, float cos) =>
        new(vector.X * cos + vector.Z * sin, vector.Y, vector.Z * cos - vector.X * sin);

    /// <summary>
    /// Both ends of every capsule of <paramref name="player"/> in world space, as <see cref="PoseBank.Ends"/>
    /// lays them out.
    /// </summary>
    public static void Capsules(in PlayerState player, Span<Vector3> ends)
    {
        var bank = PoseBank.For(player.Body);
        bank.Ends(player.Pose, ends);
        var yaw = YawAngle.ToRadians(player.Yaw);
        for (var i = 0; i < bank.CapsuleCount * 2; i++)
        {
            ends[i] = player.Position + ends[i].Rotated(Vector3.Up, yaw);
        }
    }

    /// <summary>
    /// Where a segment enters the capsule from <paramref name="start"/> to <paramref name="end"/>, 0 to 1 of
    /// <paramref name="motion"/>; a start inside enters at 0.
    /// </summary>
    public static bool TryEnterCapsule(
        Vector3 start, Vector3 end, float radius, Vector3 from, Vector3 motion, out float fraction)
    {
        fraction = 0f;
        var axis = end - start;
        var toFrom = from - start;
        var axisLengthSquared = axis.LengthSquared();
        var along = axisLengthSquared > 0f ? Math.Clamp(toFrom.Dot(axis) / axisLengthSquared, 0f, 1f) : 0f;
        if ((toFrom - axis * along).LengthSquared() <= radius * radius)
        {
            return true;
        }

        var length = motion.Length();
        if (length < 1e-9f)
        {
            return false;
        }

        var direction = motion / length;
        var best = MathF.Min(EnterSphere(start, radius, from, direction), EnterSphere(end, radius, from, direction));
        best = MathF.Min(best, EnterSide(axis, axisLengthSquared, toFrom, radius, direction));
        fraction = best / length;
        return best <= length;
    }

    /// <summary>Distance along the ray to the capsule's round side between its ends, or infinity.</summary>
    private static float EnterSide(
        Vector3 axis, float axisLengthSquared, Vector3 toFrom, float radius, Vector3 direction)
    {
        var axisDotDirection = axis.Dot(direction);
        var axisDotFrom = axis.Dot(toFrom);
        var a = axisLengthSquared - axisDotDirection * axisDotDirection;
        if (a < 1e-9f)
        {
            return float.PositiveInfinity;
        }

        var b = axisLengthSquared * direction.Dot(toFrom) - axisDotFrom * axisDotDirection;
        var c = axisLengthSquared * toFrom.LengthSquared() - axisDotFrom * axisDotFrom
            - radius * radius * axisLengthSquared;
        var discriminant = b * b - a * c;
        if (discriminant < 0f)
        {
            return float.PositiveInfinity;
        }

        var distance = (-b - MathF.Sqrt(discriminant)) / a;
        var height = axisDotFrom + distance * axisDotDirection;
        return distance >= 0f && height >= 0f && height <= axisLengthSquared ? distance : float.PositiveInfinity;
    }

    /// <summary>Distance along the ray to a sphere it starts outside of, or infinity.</summary>
    private static float EnterSphere(Vector3 center, float radius, Vector3 from, Vector3 direction)
    {
        var toFrom = from - center;
        var b = direction.Dot(toFrom);
        var discriminant = b * b - (toFrom.LengthSquared() - radius * radius);
        if (discriminant < 0f)
        {
            return float.PositiveInfinity;
        }

        var distance = -b - MathF.Sqrt(discriminant);
        return distance >= 0f ? distance : float.PositiveInfinity;
    }
}
