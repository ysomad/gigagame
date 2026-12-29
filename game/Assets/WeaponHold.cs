using Game.Combat.Weapons;

using System;

using Godot;

namespace Game.Assets;

/// <summary>
/// How one gun is held, placed by eye in its hold bench (<see cref="ModelPaths.Hold"/>, drawn live in the editor by
/// <see cref="Holds.HoldBench"/>): where the hands sit on it and how their fingers close, shared by the first-person
/// arms and other players; where the eye sees it at the hip and how far ahead its rear sight sits scoped; on a long
/// gun, where other players carry it on the chest. Read once per gun; in the editor again on demand, so a saved change
/// shows.
/// </summary>
public sealed class WeaponHold
{
    /// <summary>The right hand bone in the gun's space: wrist at its origin, turned as the hand.</summary>
    public const string RightHandMarker = "RightHand";

    /// <summary>The left hand bone on a long gun, in the gun's space.</summary>
    public const string LeftHandMarker = "LeftHand";

    /// <summary>The eye around the gun at the hip, looking along its -Z.</summary>
    public const string FirstPersonNode = "FirstPerson";

    /// <summary>
    /// Under <see cref="FirstPersonNode"/>: how far ahead of the eye the rear sight sits scoped (only its Z).
    /// </summary>
    public const string ScopedMarker = "Scoped";

    /// <summary>The side view: the character, facing -Z as in the game.</summary>
    public const string SideNode = "Side";

    /// <summary>Under <see cref="SideNode"/>: follows the upper chest bone, without scale.</summary>
    public const string ChestNode = "Chest";

    /// <summary>
    /// Under <see cref="ChestNode"/>: where a long gun is carried, the back of its stock at the origin.
    /// </summary>
    public const string CarryNode = "Carry";

    private const float DefaultSightDistance = 0.25f;

    private static readonly Transform3D DefaultHip = new(Basis.Identity, new Vector3(0.2f, -0.15f, -0.4f));

    private static readonly WeaponHold?[] Read = new WeaponHold?[(int)WeaponCatalog.LastId + 1];

    private WeaponHold(bool found, Transform3D rightHand, Transform3D? leftHand, Transform3D hip, float sightDistance,
        Transform3D? carry, HandCurl rightFingers = default, HandCurl leftFingers = default)
    {
        RightFingers = rightFingers;
        LeftFingers = leftFingers;
        Found = found;
        RightHand = rightHand;
        HandGrip = rightHand.AffineInverse();
        LeftHand = leftHand;
        Hip = hip;
        SightDistance = sightDistance;
        Carry = carry;
    }

    /// <summary>False when the bench is missing: the defaults hold the gun somewhere.</summary>
    public bool Found { get; }

    /// <summary>The right hand bone in the gun's space, without scale.</summary>
    public Transform3D RightHand { get; }

    /// <summary>The gun in the right hand bone's frame without scale: what follows the hand.</summary>
    public Transform3D HandGrip { get; }

    /// <summary>The left hand bone in the gun's space, without scale; null for a gun held in one hand.</summary>
    public Transform3D? LeftHand { get; }

    /// <summary>The gun at the hip in view space: the eye at the origin, looking -Z.</summary>
    public Transform3D Hip { get; }

    /// <summary>How far ahead of the eye the rear sight sits scoped, in meters.</summary>
    public float SightDistance { get; }

    /// <summary>
    /// Where other players carry a long gun, in the upper chest bone's frame without scale: the back of the stock at
    /// the origin; null for a gun held in the hand alone.
    /// </summary>
    public Transform3D? Carry { get; }

    /// <summary>How the right hand's fingers bend on the grip beyond the clip's pose.</summary>
    public HandCurl RightFingers { get; }

    /// <summary>How the left hand's fingers bend on a long gun beyond the clip's pose.</summary>
    public HandCurl LeftFingers { get; }

    /// <summary>The hold of <paramref name="id"/>, read the first time.</summary>
    public static WeaponHold Of(WeaponId id) => Read[(int)id] ??= Load(id, ResourceLoader.CacheMode.Reuse);

    /// <summary>Reads the saved bench again, for the editor's live preview.</summary>
    public static WeaponHold Reread(WeaponId id) => Read[(int)id] = Load(id, ResourceLoader.CacheMode.Replace);

    /// <summary>The hold a bench's nodes describe: the scene being edited.</summary>
    public static WeaponHold From(Node bench) =>
        From(path => bench.GetNodeOrNull<Node3D>(path)?.Transform, name => bench.Get(name).AsSingle());

    /// <summary>
    /// The hold from <paramref name="transformAt"/>, a node's transform by its path from the bench's root, null when
    /// there is no such node, and <paramref name="number"/>, a number set on the bench's root.
    /// </summary>
    private static WeaponHold From(Func<string, Transform3D?> transformAt, Func<StringName, float> number)
    {
        var rightHand = transformAt(RightHandMarker);
        var leftHand = transformAt(LeftHandMarker);
        var firstPerson = transformAt(FirstPersonNode);
        var scoped = transformAt(FirstPersonNode + "/" + ScopedMarker);
        var carry = transformAt(SideNode + "/" + ChestNode + "/" + CarryNode);
        return new WeaponHold(
            rightHand != null && firstPerson != null,
            rightHand is { } right ? Unscaled(right) : Transform3D.Identity,
            leftHand is { } left ? Unscaled(left) : null,
            firstPerson is { } eye ? Unscaled(eye).AffineInverse() : DefaultHip,
            scoped is { } sight ? Mathf.Abs(sight.Origin.Z) : DefaultSightDistance,
            carry is { } chest ? Unscaled(chest) : null,
            new HandCurl(number(nameof(Holds.HoldBench.RightThumb)), number(nameof(Holds.HoldBench.RightIndex)),
                number(nameof(Holds.HoldBench.RightMiddle)), number(nameof(Holds.HoldBench.RightRing)),
                number(nameof(Holds.HoldBench.RightLittle)), number(nameof(Holds.HoldBench.RightThumbSpread))),
            new HandCurl(number(nameof(Holds.HoldBench.LeftThumb)), number(nameof(Holds.HoldBench.LeftIndex)),
                number(nameof(Holds.HoldBench.LeftMiddle)), number(nameof(Holds.HoldBench.LeftRing)),
                number(nameof(Holds.HoldBench.LeftLittle)), number(nameof(Holds.HoldBench.LeftThumbSpread))));
    }

    /// <summary>The same place and turn with the scale taken out.</summary>
    public static Transform3D Unscaled(Transform3D transform) =>
        new(transform.Basis.Orthonormalized(), transform.Origin);

    /// <summary>Reads the saved bench's node transforms without making its nodes (a character, a gun).</summary>
    private static WeaponHold Load(WeaponId id, ResourceLoader.CacheMode mode)
    {
        var path = ModelPaths.Hold(id);
        if (!ResourceLoader.Exists(path))
        {
            return new WeaponHold(false, Transform3D.Identity, null, DefaultHip, DefaultSightDistance, null);
        }

        var state = ResourceLoader.Load<PackedScene>(path, null, mode).GetState();
        return From(wanted => ModelLoader.SavedTransform(state, wanted),
            name => ModelLoader.SavedRootNumber(state, name));
    }
}
