using Game.Combat;
using Game.Combat.Hits;
using Game.Movement;

using System;

using Godot;

namespace Game.Simulation.Poses;

/// <summary>
/// The body's bones in every clip, sampled at load and posed each time a shot is judged. Holds the bones the
/// hitbox capsules hang on and their parents: each one's parent and, per clip, its local turn and place at
/// evenly spaced frames. A pose blends them the way the animation mixer does (places lerped, turns slerped,
/// then down the chain), so the capsules are where the drawn body is. Also each clip's length
/// and its stride. Space is the character's: feet at the origin, y up, facing -Z, at real size.
/// Each body (<see cref="BodyId"/>) has its own. The game fills them from the characters' rigs at start
/// (<c>PoseBaker</c>) and sets them with <see cref="Use"/>; until then, and in tests, <see cref="For"/> gives a
/// still body built from the hull (<see cref="CreateDefault"/>). Server and client must agree:
/// <see cref="HashAll"/> goes into the tuning hash.
/// </summary>
public sealed class PoseBank
{
    /// <summary>Frames sampled per second of clip.</summary>
    public const float FramesPerSecond = 30f;

    /// <summary>Most bones and capsules a bank holds: posing works on the stack.</summary>
    private const int MaxBones = 64;
    public const int MaxCapsules = 32;

    /// <summary>A blend can swing a limb past both clips' boxes: their union grows this much.</summary>
    private const float BlendMargin = 0.2f;

    private static readonly int ClipCount = Enum.GetValues<PoseClip>().Length;

    private readonly int[] _parents;
    private readonly Quaternion[] _restTurns;
    private readonly Transform3D _toCharacter;
    private readonly BodyPart[] _parts;
    private readonly int[] _capsuleBones;
    private readonly Transform3D[] _offsets;
    private readonly float[] _halfLengths;
    private readonly float[] _radii;
    private readonly float[] _lengths;
    private readonly ClipStride?[] _strides;

    /// <summary>Per clip: frame by frame, bone by bone.</summary>
    private readonly Quaternion[][] _turns;
    private readonly Vector3[][] _places;

    private readonly Vector3[] _boundsMin;
    private readonly Vector3[] _boundsMax;

    /// <param name="parents">Each bone's parent, before it in the list; -1 for a root.</param>
    /// <param name="restTurns">Each bone's turn at rest, which blends start from.</param>
    /// <param name="toCharacter">From the roots' space to the character's.</param>
    /// <param name="capsules">The capsules, in the order ties go.</param>
    public PoseBank(int[] parents, Quaternion[] restTurns, Transform3D toCharacter, BankCapsule[] capsules)
    {
        if (parents.Length is 0 or > MaxBones || capsules.Length is 0 or > MaxCapsules
            || restTurns.Length != parents.Length)
        {
            throw new ArgumentException($"1 to {MaxBones} bones, each with a rest, and 1 to {MaxCapsules} capsules.");
        }

        for (var bone = 0; bone < parents.Length; bone++)
        {
            if (parents[bone] >= bone)
            {
                throw new ArgumentException($"Bone {bone} comes before its parent.");
            }
        }

        _parents = parents;
        _restTurns = restTurns;
        _toCharacter = toCharacter;
        _parts = new BodyPart[capsules.Length];
        _capsuleBones = new int[capsules.Length];
        _offsets = new Transform3D[capsules.Length];
        _halfLengths = new float[capsules.Length];
        _radii = new float[capsules.Length];
        for (var i = 0; i < capsules.Length; i++)
        {
            _parts[i] = capsules[i].Part;
            _capsuleBones[i] = capsules[i].Bone;
            _offsets[i] = capsules[i].Offset;
            _halfLengths[i] = capsules[i].HalfLength;
            _radii[i] = capsules[i].Radius;
        }

        _lengths = new float[ClipCount];
        _strides = new ClipStride?[ClipCount];
        _turns = new Quaternion[ClipCount][];
        _places = new Vector3[ClipCount][];
        _boundsMin = new Vector3[ClipCount];
        _boundsMax = new Vector3[ClipCount];
    }

    private static readonly PoseBank[] Banks = CreateDefaults();

    private int BoneCount => _parents.Length;

    public int CapsuleCount => _parts.Length;

    /// <summary>The bank the simulation plays <paramref name="body"/> with.</summary>
    public static PoseBank For(BodyId body) => Banks[(int)body];

    /// <summary>Sets <paramref name="body"/>'s bank for the process, once at start, before any tick.</summary>
    public static void Use(BodyId body, PoseBank bank)
    {
        bank.CheckComplete();
        Banks[(int)body] = bank;
    }

    /// <summary>Every body's <see cref="Hash"/>, mixed in body order. Call once per connection.</summary>
    public static uint HashAll()
    {
        var hash = Fnv.Offset;
        foreach (var bank in Banks)
        {
            hash = Fnv.Mix(hash, bank.Hash());
        }

        return hash;
    }

    /// <summary>
    /// Sets one clip: each bone's local turn and place for each frame, the first frame at the clip's start and
    /// the last at its end.
    /// </summary>
    public void SetClip(
        PoseClip clip, float length, ClipStride? stride, Quaternion[] turns, Vector3[] places)
    {
        if (length <= 0f || turns.Length == 0 || turns.Length % BoneCount != 0 || places.Length != turns.Length)
        {
            throw new ArgumentException($"Clip {clip}: needs a length and whole frames of {BoneCount} bones.");
        }

        var index = (int)clip;
        _lengths[index] = length;
        _strides[index] = stride;
        _turns[index] = turns;
        _places[index] = places;
        MeasureBounds(index, turns.Length / BoneCount);
    }

    public BodyPart Part(int capsule) => _parts[capsule];

    public float Radius(int capsule) => _radii[capsule];

    /// <summary>Seconds the clip lasts at its own speed.</summary>
    public float Length(PoseClip clip) => _lengths[(int)clip];

    /// <summary>How a walking clip walks; null for the others.</summary>
    public ClipStride? Stride(PoseClip clip) => _strides[(int)clip];

    /// <summary>
    /// Both ends of every capsule in <paramref name="pose"/>, blended as it blends: capsule i's at 2i and 2i + 1
    /// of <paramref name="ends"/>, at least twice <see cref="CapsuleCount"/> long. A blend weighs places
    /// linearly and turns as the animation mixer does, each clip's turn away from rest by its weight.
    /// </summary>
    public void Ends(in PlayerPose pose, Span<Vector3> ends)
    {
        Span<Transform3D> bones = stackalloc Transform3D[BoneCount];
        var fromWeight = pose.BlendTicks > 0 ? pose.FromWeight : 0f;
        for (var bone = 0; bone < BoneCount; bone++)
        {
            Local(pose.Clip, pose.PhaseFraction, bone, out var turn, out var place);
            if (fromWeight > 0f)
            {
                Local(pose.FromClip, pose.FromPhaseFraction, bone, out var fromTurn, out var fromPlace);
                var rest = _restTurns[bone];
                var away = rest.Inverse();
                turn = (rest * Quaternion.Identity.Slerp(away * turn, 1f - fromWeight)
                    * Quaternion.Identity.Slerp(away * fromTurn, fromWeight)).Normalized();
                place = place.Lerp(fromPlace, fromWeight);
            }

            var local = new Transform3D(new Basis(turn), place);
            var parent = _parents[bone];
            bones[bone] = parent < 0 ? _toCharacter * local : bones[parent] * local;
        }

        for (var i = 0; i < CapsuleCount; i++)
        {
            var place = bones[_capsuleBones[i]] * _offsets[i];
            ends[i * 2] = place * new Vector3(0f, -_halfLengths[i], 0f);
            ends[i * 2 + 1] = place * new Vector3(0f, _halfLengths[i], 0f);
        }
    }

    /// <summary>A box around every capsule of the pose, in the character's space.</summary>
    public void Bounds(in PlayerPose pose, out Vector3 min, out Vector3 max)
    {
        min = _boundsMin[(int)pose.Clip];
        max = _boundsMax[(int)pose.Clip];
        if (pose.BlendTicks > 0)
        {
            min = min.Min(_boundsMin[(int)pose.FromClip]) - Vector3.One * BlendMargin;
            max = max.Max(_boundsMax[(int)pose.FromClip]) + Vector3.One * BlendMargin;
        }
    }

    /// <summary>FNV-1a over everything a tick reads from the bank. Call once per connection.</summary>
    public uint Hash()
    {
        var hash = Fnv.Offset;
        for (var bone = 0; bone < BoneCount; bone++)
        {
            hash = Fnv.Mix(hash, (uint)_parents[bone]);
            hash = Mix(hash, _restTurns[bone]);
        }

        hash = Mix(hash, _toCharacter);
        for (var i = 0; i < CapsuleCount; i++)
        {
            hash = Fnv.Mix(hash, (uint)_parts[i]);
            hash = Fnv.Mix(hash, (uint)_capsuleBones[i]);
            hash = Mix(hash, _offsets[i]);
            hash = Fnv.Mix(hash, _halfLengths[i]);
            hash = Fnv.Mix(hash, _radii[i]);
        }

        for (var clip = 0; clip < ClipCount; clip++)
        {
            hash = Fnv.Mix(hash, _lengths[clip]);
            hash = Fnv.Mix(hash, _strides[clip]?.Speed ?? 0f);
            hash = Fnv.Mix(hash, _strides[clip]?.LeftDownFraction ?? 0f);
            for (var i = 0; i < _turns[clip].Length; i++)
            {
                hash = Mix(hash, _turns[clip][i]);
                hash = Mix(hash, _places[clip][i]);
            }
        }

        return hash;
    }

    /// <summary>
    /// A still body for every clip, from the hull: head, neck, chest, belly, arms and legs, each on a bone of its
    /// own, lowered with the hull of the clip's stance. What tests hit, and what the game plays without the
    /// character model.
    /// </summary>
    public static PoseBank CreateDefault()
    {
        const float scale = MovementSettings.PlayerScale;
        var height = MovementSettings.HullHeight;
        var head = 0.11f * scale;
        var capsules = new[]
        {
            Upright(BodyPart.Head, 0, height - head * 1.6f, head * 0.6f, head),
            Upright(BodyPart.Chest, 1, height - head * 2.4f, head * 0.3f, 0.06f * scale),
            Upright(BodyPart.Chest, 2, 0.715f * height, 0.035f * height, 0.15f * scale),
            Upright(BodyPart.Chest, 3, 0.55f * height, 0.05f * height, 0.13f * scale),
            Upright(BodyPart.Hands, 4, 0.615f * height, 0.165f * height, 0.05f * scale),
            Upright(BodyPart.Hands, 5, 0.615f * height, 0.165f * height, 0.05f * scale),
            Upright(BodyPart.Legs, 6, 0.26f * height, 0.21f * height, 0.08f * scale),
            Upright(BodyPart.Legs, 7, 0.26f * height, 0.21f * height, 0.08f * scale),
        };
        var sides = new[] { 0f, 0f, 0f, 0f, -0.25f * scale, 0.25f * scale, -0.09f * scale, 0.09f * scale };
        var parents = new[] { -1, -1, -1, -1, -1, -1, -1, -1 };
        var rests = new Quaternion[parents.Length];
        Array.Fill(rests, Quaternion.Identity);
        var bank = new PoseBank(parents, rests, Transform3D.Identity, capsules);
        foreach (var clip in Enum.GetValues<PoseClip>())
        {
            var lowered = height - MovementSettings.HullHeightOf(StanceOf(clip));
            var turns = new Quaternion[parents.Length];
            var places = new Vector3[parents.Length];
            for (var bone = 0; bone < parents.Length; bone++)
            {
                turns[bone] = Quaternion.Identity;
                var center = capsules[bone].Offset.Origin.Y;
                places[bone] = new Vector3(sides[bone], Math.Max(center - lowered, capsules[bone].Radius) - center, 0f);
            }

            bank.SetClip(clip, 1f, null, turns, places);
        }

        return bank;
    }

    private static PoseBank[] CreateDefaults()
    {
        var banks = new PoseBank[Enum.GetValues<BodyId>().Length];
        Array.Fill(banks, CreateDefault());
        return banks;
    }

    private static BankCapsule Upright(BodyPart part, int bone, float center, float halfLength, float radius) =>
        new(part, bone, new Transform3D(Basis.Identity, new Vector3(0f, center, 0f)), halfLength, radius);

    private static Stance StanceOf(PoseClip clip) => clip switch
    {
        PoseClip.CrouchIdle or PoseClip.CrouchMove or PoseClip.Death => Stance.Crouching,
        PoseClip.SlideStart or PoseClip.Slide or PoseClip.SlideExit => Stance.Sliding,
        _ => Stance.Standing,
    };

    private static uint Mix(uint hash, Vector3 value)
    {
        hash = Fnv.Mix(hash, value.X);
        hash = Fnv.Mix(hash, value.Y);
        return Fnv.Mix(hash, value.Z);
    }

    private static uint Mix(uint hash, Quaternion value)
    {
        hash = Mix(hash, new Vector3(value.X, value.Y, value.Z));
        return Fnv.Mix(hash, value.W);
    }

    private static uint Mix(uint hash, Transform3D value)
    {
        hash = Mix(hash, value.Basis.Row0);
        hash = Mix(hash, value.Basis.Row1);
        hash = Mix(hash, value.Basis.Row2);
        return Mix(hash, value.Origin);
    }

    /// <summary>
    /// A bone's local turn and place at <paramref name="phase"/> (0 to 1), between the frames around it.
    /// </summary>
    private void Local(PoseClip clip, float phase, int bone, out Quaternion turn, out Vector3 place)
    {
        var turns = _turns[(int)clip];
        var places = _places[(int)clip];
        var lastFrame = turns.Length / BoneCount - 1;
        var position = Math.Clamp(phase, 0f, 1f) * lastFrame;
        var frame = Math.Min((int)position, Math.Max(lastFrame - 1, 0));
        var next = Math.Min(frame + 1, lastFrame);
        var blend = position - frame;
        var at = frame * BoneCount + bone;
        var nextAt = next * BoneCount + bone;
        turn = blend > 0f ? turns[at].Slerp(turns[nextAt], blend) : turns[at];
        place = places[at].Lerp(places[nextAt], blend);
    }

    private void MeasureBounds(int clip, int frames)
    {
        Span<Vector3> ends = stackalloc Vector3[CapsuleCount * 2];
        var min = Vector3.One * float.MaxValue;
        var max = Vector3.One * float.MinValue;
        var maxRadius = 0f;
        foreach (var radius in _radii)
        {
            maxRadius = MathF.Max(maxRadius, radius);
        }

        for (var frame = 0; frame < frames; frame++)
        {
            var phase = frames > 1 ? (float)frame / (frames - 1) : 0f;
            Ends(new PlayerPose { Clip = (PoseClip)clip, Phase = PhaseOf(phase) }, ends);
            foreach (var end in ends)
            {
                min = min.Min(end);
                max = max.Max(end);
            }
        }

        _boundsMin[clip] = min - Vector3.One * maxRadius;
        _boundsMax[clip] = max + Vector3.One * maxRadius;
    }

    /// <summary>The phase step nearest a fraction, the end of the clip included.</summary>
    private static ushort PhaseOf(float fraction) =>
        (ushort)Math.Min((int)MathF.Round(fraction * PlayerPose.PhaseSteps), PlayerPose.PhaseSteps - 1);

    private void CheckComplete()
    {
        for (var clip = 0; clip < ClipCount; clip++)
        {
            if (_turns[clip] == null)
            {
                throw new InvalidOperationException($"Pose bank has no clip {(PoseClip)clip}.");
            }
        }
    }
}
