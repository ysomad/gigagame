using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using Godot;

namespace Game.Characters;

/// <summary>
/// One moment of the own weapon's motion in first person, each part a fraction of its own time: how far through a
/// reload, through the time between shots, through drawing, through a shot's kick; the step bob, the sway, how far the
/// sights are up. <see cref="ViewmodelPose"/> turns it into places.
/// </summary>
public readonly record struct ViewmodelMoment
{
    /// <summary>0 to 1 through a reload; 0 when not reloading.</summary>
    public float Reload { get; init; }

    /// <summary>0 to 1 through the time between shots after a shot; 0 when idle.</summary>
    public float Cycle { get; init; }

    /// <summary>1 as the weapon is taken in hand, down to 0 once it is up.</summary>
    public float Draw { get; init; }

    /// <summary>1 at a shot, down to 0 once its kick is over.</summary>
    public float Kick { get; init; }

    /// <summary>The bob's rhythm in radians: a dip every half turn, a sway every turn.</summary>
    public float BobPhase { get; init; }

    /// <summary>0 standing still to 1 at walking speed.</summary>
    public float BobWeight { get; init; }

    /// <summary>The weapon trailing the view, in radians: yaw, pitch.</summary>
    public Vector2 Sway { get; init; }

    /// <summary>0 at the hip, 1 with the sights up.</summary>
    public float Scope { get; init; }
}

/// <summary>
/// Where the own weapon sits in first person at a <see cref="ViewmodelMoment"/>, its family moving its own way
/// (<see cref="ViewmodelMotion"/>): the rig it hangs from (kick, bob, sway) and the gun's place in it (at the hip or
/// the sights, dipped for a reload, worked between shots, lowered while drawn). Used by the game's
/// <see cref="Viewmodel"/> and the editor's preview of the viewmodel scene alike. View space: the eye at the origin,
/// looking -Z.
/// </summary>
public static class ViewmodelPose
{
    /// <summary>What is left of bob, sway and kick with the sights up, so the aim stays steady.</summary>
    public const float ScopedMotion = 0.25f;

    /// <summary>Scoped, the muzzle rises this part of the hip kick, turning about the rear sight.</summary>
    public const float ScopedKickPitch = 0.6f;

    /// <summary>Metres between steps the bob guesses between footsteps; each one sets it right.</summary>
    public const float BobStepDistance = 2.4f;

    /// <summary>Scoped, the kick goes straight back along the view axis, so the sights stay centered.</summary>
    public static readonly Vector3 ScopedKickOffset = new(0f, 0f, 0.035f);

    private const float BobHeight = 0.012f;
    private const float BobSide = 0.015f;

    // Reload, as parts of its time: dip in, hold low (the magazine goes in with a bump), rack, back up.
    private const float DipInEnd = 0.2f;
    private const float MagazineInStart = 0.5f;
    private const float MagazineInEnd = 0.62f;
    private const float RackStart = 0.78f;
    private const float RackEnd = 0.9f;
    private const float DipOutStart = 0.75f;
    private const float DipOutEnd = 0.95f;
    private const float MagazineBump = 0.03f;
    private const float RackBack = 0.035f;
    private const float RackPitch = 0.15f;

    /// <summary>Seconds a preview takes the sights up when the weapon raises them at once.</summary>
    private const float MinScopeSeconds = 0.2f;

    /// <summary>
    /// The rig the gun hangs from: kicked back and up, turning about the eye at the hip or the rear sight
    /// <paramref name="sightDistance"/> ahead scoped; bobbing and swaying, less with the sights up.
    /// </summary>
    public static Transform3D Rig(ViewmodelMotion motion, float sightDistance, in ViewmodelMoment moment)
    {
        var kick = moment.Kick > 0f ? Mathf.Ease(moment.Kick, 2f) : 0f;
        var bob = new Vector3(
            Mathf.Sin(moment.BobPhase) * BobSide, -Mathf.Abs(Mathf.Cos(moment.BobPhase)) * BobHeight, 0f)
            * moment.BobWeight;
        var steady = Mathf.Lerp(1f, ScopedMotion, moment.Scope);
        var offset = motion.KickOffset.Lerp(ScopedKickOffset, moment.Scope) * kick + bob * steady;
        var pivot = new Vector3(0f, 0f, -sightDistance) * moment.Scope;
        var pitch = motion.KickPitch * kick * Mathf.Lerp(1f, ScopedKickPitch, moment.Scope);
        var kickTurn = new Basis(Vector3.Right, pitch);
        var sway = Basis.FromEuler(new Vector3(moment.Sway.Y, moment.Sway.X, 0f) * steady);
        return new Transform3D(Basis.Identity, offset)
            * new Transform3D(kickTurn, pivot - kickTurn * pivot)
            * new Transform3D(sway, Vector3.Zero);
    }

    /// <summary>
    /// The gun's place in the rig: <paramref name="hip"/> or, as far as the sights are up, <paramref name="scoped"/>
    /// (<see cref="Scoped"/>); dipped and tilted for a reload, the magazine bumped in and racked, worked between shots,
    /// lowered while drawn.
    /// </summary>
    public static Transform3D Held(
        ViewmodelMotion motion, Transform3D hip, Transform3D scoped, in ViewmodelMoment moment)
    {
        var reload = moment.Reload;
        var low = Mathf.SmoothStep(0f, DipInEnd, reload) * (1f - Mathf.SmoothStep(DipOutStart, DipOutEnd, reload));
        var bump = Pulse(reload, MagazineInStart, MagazineInEnd);
        var rack = Pulse(reload, RackStart, RackEnd);
        var worked = Pulse(moment.Cycle, motion.CycleStart, motion.CycleEnd);
        var drawn = Mathf.Ease(moment.Draw, 2f);
        var held = hip.InterpolateWith(scoped, moment.Scope);
        var offset = motion.ReloadDip * low + new Vector3(0f, MagazineBump * bump, RackBack * rack)
            + motion.CycleOffset * worked + motion.DrawDrop * drawn;
        var tilt = Basis.FromEuler(motion.ReloadTilt * low + new Vector3(RackPitch * rack, 0f, 0f)
            + motion.CycleTurn * worked + motion.DrawTilt * drawn);
        return new Transform3D(held.Basis * tilt, held.Origin + offset);
    }

    /// <summary>The left wrist, from where it rests, slid along the gun while a pump is worked.</summary>
    public static Vector3 LeftHand(ViewmodelMotion motion, Vector3 rest, in ViewmodelMoment moment) =>
        rest + motion.LeftHandCycle * Pulse(moment.Cycle, motion.CycleStart, motion.CycleEnd);

    /// <summary>
    /// The gun scoped: the line from its rear sight to its front sight on the view axis, pointing ahead, the rear
    /// sight <paramref name="sightDistance"/> ahead of the eye, so the sights sit on the screen's center whatever the
    /// field of view. Sights in the gun's space; <paramref name="gun"/> is the gun's place in the viewmodel, which may
    /// sit off its origin.
    /// </summary>
    public static Transform3D Scoped(Vector3 rearSight, Vector3 frontSight, float sightDistance, Transform3D gun)
    {
        var back = (rearSight - frontSight).Normalized();
        var right = Vector3.Up.Cross(back).Normalized();
        var turn = new Basis(right, back.Cross(right), back).Transposed();
        var place = new Transform3D(turn, new Vector3(0f, 0f, -sightDistance) - turn * rearSight);
        return place * gun.AffineInverse();
    }

    /// <summary>
    /// The preview's moment <paramref name="phase"/> (0 to 1) through <paramref name="animation"/> of a weapon moving
    /// as <paramref name="motion"/> with <paramref name="stats"/>: a walk is two steps; a shot its kick and, for a gun
    /// worked between shots, its cycle; the sights come up from the hip.
    /// </summary>
    public static ViewmodelMoment Moment(
        ViewmodelAnimation animation, float phase, ViewmodelMotion motion, WeaponStats stats)
    {
        phase = Mathf.Clamp(phase, 0f, 1f);
        switch (animation)
        {
            case ViewmodelAnimation.Walk:
                return new ViewmodelMoment { BobPhase = phase * Mathf.Tau, BobWeight = 1f };
            case ViewmodelAnimation.Fire:
                var seconds = phase * Seconds(animation, motion, stats);
                var cycleSeconds = SimulationRate.ToSeconds(stats.ShotTicks);
                return new ViewmodelMoment
                {
                    Kick = Mathf.Max(1f - seconds / motion.KickSeconds, 0f),
                    Cycle = motion.HasCycle && seconds < cycleSeconds ? seconds / cycleSeconds : 0f,
                };
            case ViewmodelAnimation.Reload:
                return new ViewmodelMoment { Reload = phase };
            case ViewmodelAnimation.Draw:
                return new ViewmodelMoment { Draw = 1f - phase };
            case ViewmodelAnimation.Scope:
                return new ViewmodelMoment { Scope = phase };
            default:
                return default;
        }
    }

    /// <summary>Seconds <paramref name="animation"/> takes, played in the preview.</summary>
    public static float Seconds(ViewmodelAnimation animation, ViewmodelMotion motion, WeaponStats stats) =>
        animation switch
        {
            ViewmodelAnimation.Walk => 2f * BobStepDistance / MovementSettings.WalkSpeed,
            ViewmodelAnimation.Fire => motion.HasCycle
                ? Mathf.Max(motion.KickSeconds, SimulationRate.ToSeconds(stats.ShotTicks))
                : motion.KickSeconds,
            ViewmodelAnimation.Reload => SimulationRate.ToSeconds(stats.ReloadTicks),
            ViewmodelAnimation.Draw => SimulationRate.ToSeconds(stats.DrawTicks),
            ViewmodelAnimation.Scope => Mathf.Max(SimulationRate.ToSeconds(stats.ScopeInTicks), MinScopeSeconds),
            _ => 1f,
        };

    /// <summary>A bump from 0 up to 1 and back between <paramref name="start"/> and <paramref name="end"/>.</summary>
    private static float Pulse(float progress, float start, float end) =>
        progress > start && progress < end ? Mathf.Sin(Mathf.Pi * (progress - start) / (end - start)) : 0f;
}
