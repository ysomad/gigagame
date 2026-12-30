using Game.Assets;
using Game.Characters;
using Game.Simulation;
using Game.Simulation.Poses;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Tools;

/// <summary>
/// Checks that the body players see is the hitbox the server hits: poses a drawn <see cref="CharacterModel"/> as the
/// simulation says and reads its capsules off the skeleton, against its body's bank (<see cref="PoseBank.For"/>), for
/// every body and clip at several phases and while blending. Also that the bank was baked from the rig, and walking
/// clips have strides. Run with <c>godot-mono --headless --path game -- --pose-check</c>; exits 1 on failure.
/// </summary>
public partial class PoseCheck : Node3D
{
    /// <summary>Frames are sampled at <see cref="PoseBank.FramesPerSecond"/> and slerped: this close matches.</summary>
    private const float Tolerance = 0.01f;

    private static readonly float[] Phases = { 0f, 0.31f, 0.5f, 0.77f, 0.99f };

    private readonly List<string> _failures = new();
    private readonly CharacterModel[] _characters = new CharacterModel[Enum.GetValues<BodyId>().Length];
    private int _frames;

    public override void _Ready()
    {
        foreach (var body in Enum.GetValues<BodyId>())
        {
            _characters[(int)body] = new CharacterModel(Colors.White, body);
            AddChild(_characters[(int)body]);
        }
    }

    public override void _Process(double delta)
    {
        // One frame for the character to settle into the tree.
        if (++_frames < 2)
        {
            return;
        }

        foreach (var body in Enum.GetValues<BodyId>())
        {
            Check(body);
        }

        foreach (var failure in _failures)
        {
            GD.PrintErr(failure);
        }

        GD.Print(_failures.Count == 0 ? "pose check passed" : $"pose check FAILED: {_failures.Count} problems");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private void Check(BodyId body)
    {
        var bank = PoseBank.For(body);
        var character = _characters[(int)body];
        if (bank.Hash() == PoseBank.CreateDefault().Hash() || character is not { IsLoaded: true, Skeleton: { } })
        {
            _failures.Add($"{body}: no baked bank or no character: is the model imported and the rig there?");
            return;
        }

        foreach (var clip in PoseBaker.StrideClips)
        {
            if (bank.Stride(clip) is not { Speed: > 0f })
            {
                _failures.Add($"{body}: {clip} has no stride");
            }
        }

        var rig = GD.Load<PackedScene>(ModelPaths.HitboxRig(body)).Instantiate<Node3D>();
        AddChild(rig);
        var capsules = PoseBaker.Capsules(rig, character.Skeleton);
        RemoveChild(rig);
        rig.Free();
        if (capsules.Count != bank.CapsuleCount)
        {
            _failures.Add($"{body}: rig has {capsules.Count} capsules, bank {bank.CapsuleCount}");
            return;
        }

        foreach (var clip in Enum.GetValues<PoseClip>())
        {
            foreach (var phase in Phases)
            {
                Compare(body, capsules, Pose(clip, phase, PoseClip.Idle, 0f, 0));
            }
        }

        var half = (byte)(PlayerAnimation.BlendTicks / 2);
        Compare(body, capsules, Pose(PoseClip.Run, 0.2f, PoseClip.Idle, 0.6f, half));
        Compare(body, capsules, Pose(PoseClip.Slide, 0.4f, PoseClip.SlideStart, 0.9f, half));
        Compare(body, capsules, Pose(PoseClip.GetUp, 0.3f, PoseClip.Death, 0.5f, half));
    }

    private static PlayerPose Pose(PoseClip clip, float phase, PoseClip from, float fromPhase, byte blendTicks) =>
        new()
        {
            Clip = clip,
            Phase = ToPhase(phase),
            FromClip = from,
            FromPhase = ToPhase(fromPhase),
            BlendTicks = blendTicks,
        };

    private static ushort ToPhase(float fraction) => (ushort)(fraction * (PlayerPose.PhaseSteps - 1));

    private void Compare(BodyId body, List<RigCapsule> capsules, in PlayerPose pose)
    {
        var character = _characters[(int)body];
        var skeleton = character.Skeleton!;
        character.ShowPose(pose);
        var toCharacter = character.GlobalTransform.AffineInverse() * skeleton.GlobalTransform;
        Span<Vector3> ends = stackalloc Vector3[capsules.Count * 2];
        PoseBank.For(body).Ends(pose, ends);
        for (var i = 0; i < capsules.Count; i++)
        {
            PoseBaker.Ends(skeleton, toCharacter, capsules[i], out var drawnStart, out var drawnEnd);
            var off = Mathf.Max(drawnStart.DistanceTo(ends[i * 2]), drawnEnd.DistanceTo(ends[i * 2 + 1]));
            if (off > Tolerance)
            {
                _failures.Add(
                    $"{body}: {pose.Clip} at {pose.PhaseFraction:0.00} "
                    + $"(from {pose.FromClip}, {pose.BlendTicks} ticks): "
                    + $"capsule {i} ({skeleton.GetBoneName(capsules[i].Bone)}) is {off:0.000} m off");
            }
        }
    }
}
