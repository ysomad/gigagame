using Game.Combat.Weapons;
using Game.Simulation;

using System;

using Godot;

namespace Game.Combat.Explosions;

/// <summary>
/// A gun blowing up in its holder's hands. Whether a shot does is up to the server; where the pieces fly is a
/// hash of things every client knows already (the match seed, the holder's id and life), so clients throw the
/// drawn pieces where the server's fragments went without a word on the wire.
/// </summary>
public static class GunExplosion
{
    /// <summary>The most pieces a gun throws, for drawing them.</summary>
    public const int MaxFragments = 32;

    /// <summary>Where the gun is when it goes: ahead of the eye, lower right, as held.</summary>
    private static readonly Vector3 GunOffset = new(0.15f, -0.25f, -0.4f);

    /// <summary>Whether shots of <paramref name="weapon"/> can blow it up.</summary>
    public static bool CanExplode(WeaponId weapon) => WeaponCatalog.Stats(weapon).MishapChance > 0f;

    /// <summary>
    /// Whether shot number <paramref name="shot"/> (1 for the first since the gun was picked up) may blow it up:
    /// the first <see cref="WeaponStats.MishapSafeShots"/> never do.
    /// </summary>
    public static bool MayExplode(WeaponStats stats, int shot) =>
        stats.MishapChance > 0f && shot > stats.MishapSafeShots;

    /// <summary>Whether the shot blows up, given a draw in [0, 1).</summary>
    public static bool Explodes(WeaponStats stats, int shot, float draw) =>
        MayExplode(stats, shot) && draw < stats.MishapChance;

    /// <summary>
    /// The gun's place in the world for a holder looking along <paramref name="aim"/> from <paramref name="eye"/>.
    /// </summary>
    public static Vector3 Origin(Vector3 eye, Vector3 aim)
    {
        var side = MathF.Abs(aim.Y) > 0.99f ? Vector3.Right : aim.Cross(Vector3.Up).Normalized();
        var up = side.Cross(aim);
        return eye + side * GunOffset.X + up * GunOffset.Y - aim * GunOffset.Z;
    }

    /// <summary>
    /// The point of <paramref name="target"/> a blast must reach: halfway from the feet to the eye of its stance.
    /// </summary>
    public static Vector3 BlastPoint(in PlayerState target) => (target.Position + Aim.Eye(target)) / 2f;

    /// <summary>
    /// Whether <paramref name="target"/> stands within <paramref name="stats"/>' blast of a gun going off at
    /// <paramref name="origin"/>; whether a wall shields it is the caller's to check.
    /// </summary>
    public static bool IsInBlast(WeaponStats stats, Vector3 origin, in PlayerState target) =>
        origin.DistanceSquaredTo(BlastPoint(target)) <= stats.BlastRadius * stats.BlastRadius;

    /// <summary>Unit direction of piece <paramref name="index"/>, spread evenly over the sphere by a hash.</summary>
    public static Vector3 FragmentDirection(uint matchSeed, int entityId, byte spawnSerial, int index)
    {
        var key = ((ulong)matchSeed << 32) ^ ((ulong)(uint)entityId << 8) ^ spawnSerial;
        var bits = SeedHash.Mix(SeedHash.Mix(key) ^ (ulong)index);
        var height = SeedHash.ToUnit(bits) * 2f - 1f;
        var turn = SeedHash.ToUnit(bits >> 32) * MathF.Tau;
        var flat = MathF.Sqrt(MathF.Max(0f, 1f - height * height));
        var (sin, cos) = MathF.SinCos(turn);
        return new Vector3(flat * cos, height, flat * sin);
    }
}
