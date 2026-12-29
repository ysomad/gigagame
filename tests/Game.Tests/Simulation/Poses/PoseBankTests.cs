using Game.Combat;
using Game.Combat.Hits;
using Game.Simulation;
using Game.Simulation.Poses;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Simulation.Poses;

public class PoseBankTests
{
    /// <summary>
    /// Two bones: a hip at rest one meter up, an arm hanging off it, its capsule from the hip out to one meter
    /// along the arm's y. Idle holds the arm along +Y; Run turns the hip a quarter turn about Z over its two
    /// frames, so the arm swings to -X; Jump lifts the hip a meter.
    /// </summary>
    private static PoseBank TwoBones()
    {
        var capsule = new BankCapsule(
            BodyPart.Hands, 1, new Transform3D(Basis.Identity, new Vector3(0f, 0.5f, 0f)), 0.5f, 0.1f);
        var bank = new PoseBank(new[] { -1, 0 }, Still(), Transform3D.Identity, new[] { capsule });
        var hip = new Vector3(0f, 1f, 0f);
        var quarter = new Quaternion(Vector3.Back, MathF.PI / 2f);
        foreach (var clip in Enum.GetValues<PoseClip>())
        {
            bank.SetClip(clip, 1f, null, Still(), new[] { hip, Vector3.Zero });
        }

        bank.SetClip(
            PoseClip.Run,
            1f,
            null,
            new[] { Quaternion.Identity, Quaternion.Identity, quarter, Quaternion.Identity },
            new[] { hip, Vector3.Zero, hip, Vector3.Zero });
        bank.SetClip(PoseClip.Jump, 1f, null, Still(), new[] { hip + Vector3.Up, Vector3.Zero });
        return bank;
    }

    private static uint MaleHash() => PoseBank.For(BodyId.Male).Hash();

    private static Quaternion[] Still() => new[] { Quaternion.Identity, Quaternion.Identity };

    [Test]
    public void ACapsuleHangsOnItsBoneDownTheChain()
    {
        var ends = Ends(TwoBones(), new PlayerPose { Clip = PoseClip.Idle });

        AssertNear(ends[0], new Vector3(0f, 1f, 0f));
        AssertNear(ends[1], new Vector3(0f, 2f, 0f));
    }

    [Test]
    public void APhaseBetweenFramesTurnsTheBonesBetweenThem()
    {
        var bank = TwoBones();
        var half = Ends(bank, new PlayerPose { Clip = PoseClip.Run, Phase = PlayerPose.PhaseSteps / 2 });
        var end = Ends(bank, new PlayerPose { Clip = PoseClip.Run, Phase = ushort.MaxValue });

        var eighth = MathF.PI / 4f;
        AssertNear(half[1], new Vector3(-MathF.Sin(eighth), 1f + MathF.Cos(eighth), 0f), "on the arc, not the chord");
        AssertNear(end[1], new Vector3(-1f, 1f, 0f), 1e-3f);
    }

    [Test]
    public void ABlendWeighsBothClipsAndFadesOut()
    {
        var bank = TwoBones();
        var start = new PlayerPose
        {
            Clip = PoseClip.Jump,
            FromClip = PoseClip.Idle,
            BlendTicks = (byte)PlayerAnimation.BlendTicks,
        };
        var halfway = start;
        halfway.BlendTicks = (byte)(PlayerAnimation.BlendTicks / 2);
        var weight = (float)halfway.BlendTicks / PlayerAnimation.BlendTicks;

        AssertNear(Ends(bank, start)[0], new Vector3(0f, 1f, 0f), "all from the clip blended out");
        AssertNear(Ends(bank, halfway)[0], new Vector3(0f, 2f - weight, 0f));
    }

    [Test]
    public void BoundsHoldEveryCapsuleOfTheClip()
    {
        var bank = TwoBones();
        var pose = new PlayerPose { Clip = PoseClip.Run };
        bank.Bounds(pose, out var min, out var max);

        for (var phase = 0; phase < PlayerPose.PhaseSteps; phase += 4096)
        {
            pose.Phase = (ushort)phase;
            foreach (var end in Ends(bank, pose))
            {
                Assert.That(end.X, Is.InRange(min.X, max.X));
                Assert.That(end.Y, Is.InRange(min.Y, max.Y));
                Assert.That(end.Z, Is.InRange(min.Z, max.Z));
            }
        }
    }

    [Test]
    public void TheHashCoversThePoses()
    {
        var bank = TwoBones();
        var moved = TwoBones();
        moved.SetClip(PoseClip.Jump, 1f, null, Still(), new[] { new Vector3(0f, 3f, 0f), Vector3.Zero });

        Assert.That(bank.Hash(), Is.EqualTo(TwoBones().Hash()));
        Assert.That(moved.Hash(), Is.Not.EqualTo(bank.Hash()));
    }

    [Test]
    public void EachBodyIsHitOnItsOwnBank()
    {
        // TwoBones has one capsule, a hand from 1 m to 2 m up; the default body has no hand there.
        PoseBank.Use(BodyId.Female, TwoBones());
        try
        {
            var male = new PlayerState { Body = BodyId.Male, LifeState = LifeState.Alive };
            var female = male with { Body = BodyId.Female };
            var from = new Vector3(-5f, 1.9f, 0f);
            var motion = new Vector3(10f, 0f, 0f);

            Assert.That(Hitboxes.TryHit(female, from, motion, out var part, out _), Is.True);
            Assert.That(part, Is.EqualTo(BodyPart.Hands));
            var maleHit = Hitboxes.TryHit(male, from, motion, out var malePart, out _);
            Assert.That(maleHit && malePart == BodyPart.Hands, Is.False);
            Assert.That(PoseBank.HashAll(), Is.Not.EqualTo(Fnv.Mix(Fnv.Mix(Fnv.Offset, MaleHash()), MaleHash())));
        }
        finally
        {
            PoseBank.Use(BodyId.Female, PoseBank.CreateDefault());
        }
    }

    [Test]
    public void ABankMissingAClipIsRefused()
    {
        var capsule = new BankCapsule(BodyPart.Chest, 0, Transform3D.Identity, 0f, 0.1f);
        var bank = new PoseBank(new[] { -1 }, new[] { Quaternion.Identity }, Transform3D.Identity, new[] { capsule });

        Assert.Throws<InvalidOperationException>(() => PoseBank.Use(BodyId.Female, bank));
    }

    [Test]
    public void AChildBeforeItsParentIsRefused()
    {
        var capsule = new BankCapsule(BodyPart.Chest, 0, Transform3D.Identity, 0f, 0.1f);

        Assert.Throws<ArgumentException>(
            () => new PoseBank(new[] { 1, -1 }, Still(), Transform3D.Identity, new[] { capsule }));
    }

    private static Vector3[] Ends(PoseBank bank, in PlayerPose pose)
    {
        var ends = new Vector3[bank.CapsuleCount * 2];
        bank.Ends(pose, ends);
        return ends;
    }

    private static void AssertNear(Vector3 actual, Vector3 expected, string message = "") =>
        AssertNear(actual, expected, 1e-4f, message);

    private static void AssertNear(Vector3 actual, Vector3 expected, float tolerance, string message = "") =>
        Assert.That(actual.DistanceTo(expected), Is.LessThan(tolerance), $"{actual} vs {expected} {message}");
}
