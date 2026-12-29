using Game.Combat.Weapons;

using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// How one weapon family moves in first person: its kick, its reload (dipped in, tilted to show the magazine well,
/// racked on the way up), how it is worked between shots (a pump pulled back, a bolt rolled open) and how it comes
/// up when drawn. Offsets in meters in view space, turns in radians (pitch, yaw, roll); times as parts of the
/// action's own time. Drawing only.
/// </summary>
public sealed class ViewmodelMotion
{
    public static readonly ViewmodelMotion Pistol = new()
    {
        KickOffset = new Vector3(0f, 0.02f, 0.06f),
        KickPitch = 0.08f,
        ReloadDip = new Vector3(-0.05f, -0.1f, 0.05f),
        ReloadTilt = new Vector3(0.45f, 0.25f, 0.7f),
    };

    public static readonly ViewmodelMotion Smg = new()
    {
        KickSeconds = 0.06f,
        KickOffset = new Vector3(0f, 0.008f, 0.03f),
        KickPitch = 0.03f,
        ReloadDip = new Vector3(-0.04f, -0.12f, 0.04f),
        ReloadTilt = new Vector3(0.3f, 0.2f, 0.9f),
    };

    public static readonly ViewmodelMotion Rifle = new()
    {
        KickSeconds = 0.08f,
        KickOffset = new Vector3(0f, 0.01f, 0.045f),
        KickPitch = 0.045f,
        ReloadDip = new Vector3(-0.03f, -0.13f, 0.05f),
        ReloadTilt = new Vector3(0.35f, 0.15f, 0.8f),
    };

    /// <summary>A pump after every shot: the gun pulls back and down a little while the left hand racks it.</summary>
    public static readonly ViewmodelMotion Shotgun = new()
    {
        KickSeconds = 0.16f,
        KickOffset = new Vector3(0f, 0.03f, 0.09f),
        KickPitch = 0.14f,
        ReloadDip = new Vector3(-0.02f, -0.08f, 0.03f),
        ReloadTilt = new Vector3(0.2f, 0.1f, 1.1f),
        CycleStart = 0.25f,
        CycleEnd = 0.8f,
        CycleOffset = new Vector3(0f, -0.02f, 0.05f),
        CycleTurn = new Vector3(0.08f, 0f, 0.1f),
        LeftHandCycle = new Vector3(0f, 0f, 0.09f),
    };

    /// <summary>A bolt after every shot: the gun rolls right and dips as the bolt is worked.</summary>
    public static readonly ViewmodelMotion Sniper = new()
    {
        KickSeconds = 0.18f,
        KickOffset = new Vector3(0f, 0.03f, 0.1f),
        KickPitch = 0.16f,
        ReloadDip = new Vector3(-0.02f, -0.1f, 0.03f),
        ReloadTilt = new Vector3(0.25f, 0.2f, 0.9f),
        CycleStart = 0.2f,
        CycleEnd = 0.75f,
        CycleOffset = new Vector3(0.02f, -0.04f, 0.03f),
        CycleTurn = new Vector3(0.1f, 0.15f, -0.45f),
    };

    public float KickSeconds { get; private init; } = 0.12f;

    public Vector3 KickOffset { get; private init; }

    public float KickPitch { get; private init; }

    public Vector3 ReloadDip { get; private init; }

    public Vector3 ReloadTilt { get; private init; }

    /// <summary>When, as parts of the time between shots, the gun is worked; no cycle when they are equal.</summary>
    public float CycleStart { get; private init; }

    public float CycleEnd { get; private init; }

    public Vector3 CycleOffset { get; private init; }

    public Vector3 CycleTurn { get; private init; }

    /// <summary>How far the left hand slides along the gun while it is worked, in the gun's space.</summary>
    public Vector3 LeftHandCycle { get; private init; }

    public bool HasCycle => CycleEnd > CycleStart;

    /// <summary>
    /// Where the gun starts when drawn, from where it is held; it rises from there over the draw time.
    /// </summary>
    public Vector3 DrawDrop { get; private init; } = new(0.05f, -0.25f, 0.1f);

    public Vector3 DrawTilt { get; private init; } = new(-0.6f, 0.3f, 0.4f);

    public static ViewmodelMotion Of(WeaponFamily family) => family switch
    {
        WeaponFamily.Smg => Smg,
        WeaponFamily.Rifle => Rifle,
        WeaponFamily.Shotgun => Shotgun,
        WeaponFamily.Sniper => Sniper,
        _ => Pistol,
    };
}
