using System;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// The root of the worldmodel scene (<see cref="WorldmodelSetup"/>; the viewmodel scene's is
/// <see cref="ViewmodelPreview"/>): one child per gun, named as its <see cref="WeaponId"/>. In the editor only the
/// picked gun shows, and only it draws a preview; the game takes the child it needs.
/// </summary>
[Tool]
public partial class WeaponPicker : Node3D
{
    /// <summary>Editor only: the gun shown.</summary>
    [Export]
    public WeaponId Weapon { get; set; }

    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint())
        {
            return;
        }

        var picked = Weapon.ToString();
        foreach (var child in GetChildren())
        {
            if (child is WorldmodelSetup)
            {
                ((Node3D)child).Visible = child.Name == picked;
            }
        }
    }

    /// <summary>
    /// <paramref name="id"/>'s child of a new instance of the viewmodel or worldmodel scene at <paramref name="path"/>,
    /// out of it, the rest freed; shown, as the editor may have saved it hidden. Throws when the scene or the child is
    /// missing.
    /// </summary>
    public static T Take<T>(string path, WeaponId id) where T : Node3D
    {
        var scene = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : null;
        var root = scene?.Instantiate();
        if (root?.GetNodeOrNull(id.ToString()) is not T setup)
        {
            root?.Free();
            throw new InvalidOperationException("No " + id + " in " + path);
        }

        root.RemoveChild(setup);
        root.Free();
        setup.Visible = true;
        return setup;
    }
}
