using Game.Assets;
using Game.Combat.Weapons;
using Game.UI;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Tools;

/// <summary>
/// Bakes <see cref="WeaponIcons"/>: each weapon's model seen from its right side, every triangle flattened onto a
/// grid finer than the icon's pixels (<see cref="Silhouette"/>), fitted into the icon's box and saved as an SVG
/// texture, which stays sharp at any screen scale. Run by the build (<c>--bake-weapon-icons</c>, see gigagame.csproj)
/// when a weapon changed; quits with 1 on failure.
/// </summary>
public partial class WeaponIconBaker : Node
{
    /// <summary>Written last: the build bakes again when any weapon file is newer.</summary>
    public const string Stamp = WeaponIcons.Folder + "stamp.txt";

    /// <summary>Grid cells per icon pixel, each way.</summary>
    private const int CellsPerPixel = 4;

    /// <summary>Free pixels around the silhouette.</summary>
    private const float Padding = 0.5f;

    public override void _Ready()
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(WeaponIcons.Folder));
        var failed = false;
        foreach (var weapon in Enum.GetValues<WeaponId>())
        {
            failed |= !Bake(weapon);
        }

        if (!failed)
        {
            using var stamp = FileAccess.Open(Stamp, FileAccess.ModeFlags.Write);
            stamp.StoreLine(Time.GetDatetimeStringFromSystem(true));
        }

        GD.Print(failed ? "weapon icons: failed" : "weapon icons baked into " + WeaponIcons.Folder);
        GetTree().Quit(failed ? 1 : 0);
    }

    private bool Bake(WeaponId weapon)
    {
        var model = Weapon.Of(weapon).CreateModel();
        AddChild(model);
        var side = SideView(model);
        model.QueueFree();
        if (side.Count < 3)
        {
            GD.PushError("weapon icons: no triangles in " + weapon);
            return false;
        }

        var columns = WeaponIcons.Width * CellsPerPixel;
        var rows = WeaponIcons.Height * CellsPerPixel;
        var cells = Silhouette.Cover(Fit(side, columns, rows).ToArray(), columns, rows);
        var shapes = Silhouette.ToSvg(cells, columns, rows, 1f / CellsPerPixel, Vector2.Zero);
        var saved = ResourceSaver.Save(Ui.Icon(shapes, WeaponIcons.Width, WeaponIcons.Height),
            WeaponIcons.PathOf(weapon));
        if (saved != Error.Ok)
        {
            GD.PushError("weapon icons: cannot save " + weapon + ": " + saved);
        }

        return saved == Error.Ok;
    }

    /// <summary>Every triangle of <paramref name="model"/>, seen from its right: muzzle (-Z) to the right, up up.</summary>
    private static List<Vector2> SideView(Node3D model)
    {
        var corners = new List<Vector2>();
        foreach (var node in model.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var instance = (MeshInstance3D)node;
            var toWeapon = model.GlobalTransform.AffineInverse() * instance.GlobalTransform;
            for (var surface = 0; instance.Mesh != null && surface < instance.Mesh.GetSurfaceCount(); surface++)
            {
                AddSurface(instance.Mesh.SurfaceGetArrays(surface), toWeapon, corners);
            }
        }

        return corners;
    }

    private static void AddSurface(Godot.Collections.Array arrays, Transform3D toWeapon, List<Vector2> corners)
    {
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var count = indices.Length > 0 ? indices.Length : vertices.Length;
        for (var i = 0; i < count - count % 3; i++)
        {
            var point = toWeapon * vertices[indices.Length > 0 ? indices[i] : i];
            corners.Add(new Vector2(-point.Z, -point.Y));
        }
    }

    /// <summary>The corners scaled alike both ways to fill the grid less its padding, centered, in cells.</summary>
    private static List<Vector2> Fit(List<Vector2> corners, int columns, int rows)
    {
        var min = corners[0];
        var max = corners[0];
        foreach (var corner in corners)
        {
            min = min.Min(corner);
            max = max.Max(corner);
        }

        var size = max - min;
        var room = new Vector2(columns, rows) - Vector2.One * (2f * Padding * CellsPerPixel);
        var scale = Mathf.Min(room.X / size.X, room.Y / size.Y);
        var offset = (new Vector2(columns, rows) - size * scale) / 2f;
        var fitted = new List<Vector2>(corners.Count);
        foreach (var corner in corners)
        {
            fitted.Add((corner - min) * scale + offset);
        }

        return fitted;
    }
}
