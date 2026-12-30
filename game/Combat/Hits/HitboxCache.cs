using Game.Simulation;
using Game.Simulation.Poses;

using System;

using Godot;

namespace Game.Combat.Hits;

/// <summary>
/// The capsules of one attack's targets, posed once: every pellet and fragment of an attack meets the same rewound
/// targets, so each target's pose is worked out the first time a ray comes near it and reused after. Made once,
/// grown only if a body has more capsules than any before.
/// </summary>
public sealed class HitboxCache
{
    private readonly bool[] _posed;
    private Vector3[] _ends = Array.Empty<Vector3>();
    private int _stride;

    public HitboxCache(int maxTargets)
    {
        _posed = new bool[maxTargets];
    }

    /// <summary>Starts an attack against <paramref name="targets"/>; nothing is posed yet.</summary>
    public void Reset(ReadOnlySpan<PlayerState> targets)
    {
        var stride = _stride;
        for (var i = 0; i < targets.Length; i++)
        {
            stride = Math.Max(stride, PoseBank.For(targets[i].Body).CapsuleCount * 2);
        }

        if (stride != _stride || _ends.Length < stride * _posed.Length)
        {
            _stride = stride;
            _ends = new Vector3[stride * _posed.Length];
        }

        Array.Clear(_posed, 0, Math.Min(targets.Length, _posed.Length));
    }

    /// <summary><see cref="Hitboxes.TryHit(in PlayerState, Vector3, Vector3, float, out BodyPart, out float)"/> for
    /// target <paramref name="index"/> of the last <see cref="Reset"/>, posing it only once.</summary>
    public bool TryHit(
        int index,
        in PlayerState target,
        Vector3 from,
        Vector3 motion,
        float bulletRadius,
        out BodyPart part,
        out float fraction) =>
        Hitboxes.TryHit(target, from, motion, bulletRadius, _ends.AsSpan(index * _stride, _stride), ref _posed[index],
            out part, out fraction);
}
