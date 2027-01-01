using System;

using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using Godot;

namespace Game.Combat.Hits;

/// <summary>
/// How far a shot strays from the aim: the weapon's hip spread narrowing to its scoped one as the sights come up,
/// widened by speed, by being off the ground and by the shots just fired, narrowed crouching. Where in that cone it
/// goes is a hash of the match seed, the shooter and the tick, so the shooter's tracer, the server's ray and
/// everyone's tracers agree without a word on the wire. The pellets of a shotgun spread round that direction.
/// </summary>
public static class ShotSpread
{
    /// <summary>Speed beyond twice walking widens no more.</summary>
    private const float MaxSpeedFactor = 2f;

    /// <summary>Degrees a shot fired from <paramref name="state"/> may stray with <paramref name="stats"/>.</summary>
    public static float Degrees(in PlayerState state, WeaponStats stats)
    {
        var scopedIn = !state.Scoped ? 0f
            : stats.ScopeInTicks <= 0 ? 1f
            : Math.Min(1f, state.ScopeTicks / (float)stats.ScopeInTicks);
        var speed = PlayerMovement.HorizontalSpeed(state.Velocity) / MovementSettings.WalkSpeed;
        var spread = Mathf.Lerp(stats.HipSpread, stats.ScopedSpread, scopedIn)
            + stats.MoveSpread * Math.Min(speed, MaxSpeedFactor)
            + (state.OnGround ? 0f : stats.AirSpread)
            + state.BloomMilliDegrees / 1000f;
        var low = state.Stance is Stance.Crouching or Stance.Crawling;
        return low ? spread * stats.CrouchSpreadScale : spread;
    }

    /// <summary>
    /// Where the shot <paramref name="entityId"/> fired on <paramref name="tick"/> goes: a point spread evenly over
    /// the cone <paramref name="degrees"/> round the unit <paramref name="aim"/>.
    /// </summary>
    public static Vector3 Direction(Vector3 aim, float degrees, uint matchSeed, int entityId, long tick)
    {
        if (degrees <= 0f)
        {
            return aim;
        }

        var key = ((ulong)matchSeed << 32) ^ (uint)entityId;
        var bits = SeedHash.Mix(SeedHash.Mix(key) ^ (ulong)tick);
        var radius = MathF.Sqrt(SeedHash.ToUnit(bits));
        var turn = SeedHash.ToUnit(bits >> 32) * MathF.Tau;
        return PelletPattern.Around(aim, MathF.Tan(Mathf.DegToRad(degrees)) * radius, turn);
    }
}
