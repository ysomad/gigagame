using Game.Combat;
using Game.Simulation;
using Game.Simulation.Poses;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Assets;

/// <summary>
/// Builds each body's <see cref="PoseBank"/> at start, on server and client alike: reads the <see cref="Hitbox"/>
/// capsules of the body's rig (<see cref="ModelPaths.HitboxRig"/>) and poses its character through every clip,
/// frame by frame,
/// keeping the local turn and place of each bone a capsule hangs on and of their parents. Walking clips also
/// get their stride from the feet. Needs the scene tree to pose; takes a moment, once.
/// </summary>
public static class PoseBaker
{
    private const string CharacterNode = "Character";

    /// <summary>Samples per loop when measuring a clip's stride.</summary>
    private const int StrideSamples = 120;

    /// <summary>The clips whose feet walk: played at the player's speed, with footsteps.</summary>
    /// <summary>The walking clips whose stride is measured.</summary>
    public static readonly PoseClip[] StrideClips = { PoseClip.Run, PoseClip.Sprint, PoseClip.CrouchMove };

    /// <summary>
    /// The bank of <paramref name="body"/>'s imported character and its rig; null when either is missing.
    /// </summary>
    public static PoseBank? TryBake(Node parent, BodyId body)
    {
        var path = ModelPaths.HitboxRig(body);
        if (!ResourceLoader.Exists(path))
        {
            GD.PushWarning("No hitbox rig: ", path);
            return null;
        }

        var rig = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        parent.AddChild(rig);
        try
        {
            return Bake(rig, body);
        }
        finally
        {
            parent.RemoveChild(rig);
            rig.Free();
        }
    }

    /// <summary>The capsules of a rig scene with their bones; also used by the pose check.</summary>
    public static List<RigCapsule> Capsules(Node3D rig, Skeleton3D skeleton)
    {
        var capsules = new List<RigCapsule>();
        foreach (var node in rig.FindChildren("*", nameof(CollisionShape3D), true, false))
        {
            if (node is not Hitbox { Shape: CapsuleShape3D shape } hitbox
                || hitbox.GetParent() is not BoneAttachment3D attachment)
            {
                GD.PushWarning("Not a hitbox capsule on a bone attachment: ", node.Name);
                continue;
            }

            var bone = skeleton.FindBone(attachment.BoneName);
            if (bone < 0)
            {
                GD.PushWarning("Hitbox ", node.Name, " names no bone: ", attachment.BoneName);
                continue;
            }

            capsules.Add(new RigCapsule(hitbox.Part, bone, hitbox.Transform, shape.Radius, shape.Height));
        }

        return capsules;
    }

    /// <summary>From the skeleton's space to the character's as players draw it: turned to face -Z.</summary>
    private static Transform3D SkeletonToCharacter(Node3D character, Skeleton3D skeleton) =>
        new Transform3D(new Basis(Vector3.Up, Mathf.Pi), Vector3.Zero)
        * character.GlobalTransform.AffineInverse() * skeleton.GlobalTransform;

    /// <summary>The ends of a capsule with the skeleton as posed, in the character's space.</summary>
    public static void Ends(
        Skeleton3D skeleton, Transform3D toCharacter, in RigCapsule capsule, out Vector3 start, out Vector3 end)
    {
        var place = toCharacter * skeleton.GetBoneGlobalPose(capsule.Bone) * capsule.Offset;
        var half = Mathf.Max(capsule.Height / 2f - capsule.Radius, 0f);
        start = place * new Vector3(0f, -half, 0f);
        end = place * new Vector3(0f, half, 0f);
    }

    private static PoseBank? Bake(Node3D rig, BodyId body)
    {
        var character = rig.GetNodeOrNull<Node3D>(CharacterNode);
        var skeleton = character != null ? ModelLoader.FindSkeleton(character) : null;
        var animations = character != null ? ModelLoader.AddAnimations(character) : null;
        if (character == null || skeleton == null || animations == null)
        {
            GD.PushWarning("Hitbox rig has no character with a skeleton and clips");
            return null;
        }

        var capsules = Capsules(rig, skeleton);
        if (capsules.Count == 0)
        {
            GD.PushWarning("Hitbox rig has no capsules");
            return null;
        }

        var bones = BonesWithParents(skeleton, capsules);
        var toCharacter = SkeletonToCharacter(character, skeleton);
        var bank = NewBank(skeleton, bones, capsules, toCharacter);
        foreach (var clip in Enum.GetValues<PoseClip>())
        {
            var name = CharacterModel.ClipName(clip);
            if (!animations.HasAnimation(name))
            {
                name = CharacterModel.ClipName(PoseClip.Idle);
            }

            var length = (float)animations.GetAnimation(name).Length;
            animations.Play(name);
            var frames = Math.Max(2, (int)MathF.Ceiling(length * PoseBank.FramesPerSecond) + 1);
            var turns = new Quaternion[frames * bones.Count];
            var places = new Vector3[frames * bones.Count];
            for (var frame = 0; frame < frames; frame++)
            {
                animations.Seek(frame * length / (frames - 1), true);
                for (var i = 0; i < bones.Count; i++)
                {
                    var pose = skeleton.GetBonePose(bones[i]);
                    turns[frame * bones.Count + i] = pose.Basis.GetRotationQuaternion();
                    places[frame * bones.Count + i] = pose.Origin;
                }
            }

            var stride = Array.IndexOf(StrideClips, clip) >= 0
                ? MeasureStride(animations, skeleton, toCharacter, length)
                : null;
            bank.SetClip(clip, length, stride, turns, places);
        }

        animations.Stop();
        GD.Print("pose bank ", body, ": ", bones.Count, " bones, ", capsules.Count, " capsules, hash ", bank.Hash());
        return bank;
    }

    /// <summary>The bones the capsules hang on and every parent up to the root, each after its parent.</summary>
    private static List<int> BonesWithParents(Skeleton3D skeleton, List<RigCapsule> capsules)
    {
        var bones = new List<int>();
        foreach (var capsule in capsules)
        {
            AddWithParents(skeleton, capsule.Bone, bones);
        }

        return bones;
    }

    private static void AddWithParents(Skeleton3D skeleton, int bone, List<int> bones)
    {
        if (bone < 0 || bones.Contains(bone))
        {
            return;
        }

        AddWithParents(skeleton, skeleton.GetBoneParent(bone), bones);
        bones.Add(bone);
    }

    private static PoseBank NewBank(
        Skeleton3D skeleton, List<int> bones, List<RigCapsule> capsules, Transform3D toCharacter)
    {
        var parents = new int[bones.Count];
        var rests = new Quaternion[bones.Count];
        for (var i = 0; i < bones.Count; i++)
        {
            parents[i] = bones.IndexOf(skeleton.GetBoneParent(bones[i]));
            rests[i] = skeleton.GetBoneRest(bones[i]).Basis.GetRotationQuaternion();
        }

        var bankCapsules = new BankCapsule[capsules.Count];
        for (var i = 0; i < capsules.Count; i++)
        {
            var capsule = capsules[i];
            var halfLength = Mathf.Max(capsule.Height / 2f - capsule.Radius, 0f);
            bankCapsules[i] = new BankCapsule(
                capsule.Part, bones.IndexOf(capsule.Bone), capsule.Offset, halfLength, capsule.Radius);
        }

        return new PoseBank(parents, rests, toCharacter, bankCapsules);
    }

    private static ClipStride? MeasureStride(
        AnimationPlayer animations, Skeleton3D skeleton, Transform3D toCharacter, float length)
    {
        var left = skeleton.FindBone(ModelPaths.LeftFootBone);
        var right = skeleton.FindBone(ModelPaths.RightFootBone);
        if (left < 0 || right < 0)
        {
            return null;
        }

        var leftHeight = new float[StrideSamples];
        var leftForward = new float[StrideSamples];
        var rightHeight = new float[StrideSamples];
        var rightForward = new float[StrideSamples];
        for (var i = 0; i < StrideSamples; i++)
        {
            animations.Seek(i * length / StrideSamples, true);
            var leftFoot = toCharacter * skeleton.GetBoneGlobalPose(left).Origin;
            var rightFoot = toCharacter * skeleton.GetBoneGlobalPose(right).Origin;
            leftHeight[i] = leftFoot.Y;
            leftForward[i] = -leftFoot.Z;
            rightHeight[i] = rightFoot.Y;
            rightForward[i] = -rightFoot.Z;
        }

        return ClipStride.FromFeet(leftHeight, leftForward, rightHeight, rightForward, length);
    }
}
