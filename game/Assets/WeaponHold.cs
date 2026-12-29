using System.Collections.Generic;

using Godot;

namespace Game.Assets;

/// <summary>
/// How each <see cref="WeaponType"/> sits in the right hand, as placed by eye in its hold scene: the node
/// under the <see cref="WeaponSocket"/> (named <c>Hand</c>) is the weapon (barrel -Z, grip at the origin) in
/// the hand bone's frame without scale, in meters. Shared by the first-person arm and other players, and
/// by every weapon of the type.
/// </summary>
public static class WeaponHold
{
    private const string SocketNode = "Hand";

    private static readonly Dictionary<WeaponType, Transform3D> Holds = new();

    /// <summary>
    /// The weapon in the hand; false when the scene is missing. <paramref name="fresh"/> reads the saved file
    /// again, for the editor's live preview.
    /// </summary>
    public static bool TryGet(WeaponType type, out Transform3D hold, bool fresh = false)
    {
        if (!fresh && Holds.TryGetValue(type, out hold))
        {
            return true;
        }

        if (!TryRead(type, fresh, out hold))
        {
            return false;
        }

        Holds[type] = hold;
        return true;
    }

    /// <summary>The same place and turn with the scale taken out.</summary>
    public static Transform3D Unscaled(Transform3D transform) =>
        new(transform.Basis.Orthonormalized(), transform.Origin);

    private static bool TryRead(WeaponType type, bool fresh, out Transform3D hold)
    {
        hold = Transform3D.Identity;
        if (!ResourceLoader.Exists(type.HoldScene))
        {
            return false;
        }

        var mode = fresh ? ResourceLoader.CacheMode.Replace : ResourceLoader.CacheMode.Reuse;
        var root = ResourceLoader.Load<PackedScene>(type.HoldScene, null, mode).Instantiate<Node3D>();
        var weapon = FirstChild3D(root.GetNodeOrNull(SocketNode));
        var found = weapon != null;
        hold = found ? weapon!.Transform : hold;
        root.Free();
        return found;
    }

    private static Node3D? FirstChild3D(Node? parent)
    {
        if (parent == null)
        {
            return null;
        }

        foreach (var child in parent.GetChildren())
        {
            if (child is Node3D node)
            {
                return node;
            }
        }

        return null;
    }
}
