using Game.Assets;
using System;
using System.Collections.Generic;

using Godot;

namespace Game.Effects;

/// <summary>
/// Breaks a model into pieces when it blows up: every triangle goes to the piece whose direction its place on the
/// model points to most, seen from the model's center, so each piece is the part of the model that faces the way
/// it will fly. The model's triangles are read once (<see cref="Read"/>) and kept; each burst only sorts them.
/// </summary>
public static class MeshShatter
{
    /// <summary>One piece: its mesh around its own center, and that center in the model's space.</summary>
    public readonly record struct Piece(ArrayMesh Mesh, Vector3 Center);

    /// <summary>A model's triangles in its own space, three corners each, with each triangle's material.</summary>
    public sealed class Source
    {
        internal Source(Vector3[] corners, Material?[] materials, Vector3 center)
        {
            Corners = corners;
            Materials = materials;
            Center = center;
        }

        internal Vector3[] Corners { get; }

        internal Material?[] Materials { get; }

        /// <summary>The middle of the model's bounds, which the pieces fly out from.</summary>
        public Vector3 Center { get; }
    }

    /// <summary>Every triangle of every mesh under <paramref name="model"/>, in the model's space.</summary>
    public static Source Read(Node3D model)
    {
        var corners = new List<Vector3>();
        var materials = new List<Material?>();
        foreach (var mesh in Meshes(model))
        {
            var toModel = ToModel(model, mesh);
            for (var surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                var arrays = mesh.Mesh.SurfaceGetArrays(surface);
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var indexArray = arrays[(int)Mesh.ArrayType.Index];
                var indices = indexArray.VariantType == Variant.Type.Nil
                    ? Sequence(vertices.Length)
                    : indexArray.AsInt32Array();
                var material = mesh.GetActiveMaterial(surface);
                for (var t = 0; t + 2 < indices.Length; t += 3)
                {
                    corners.Add(toModel * vertices[indices[t]]);
                    corners.Add(toModel * vertices[indices[t + 1]]);
                    corners.Add(toModel * vertices[indices[t + 2]]);
                    materials.Add(material);
                }
            }
        }

        return new Source(corners.ToArray(), materials.ToArray(), ModelLoader.Bounds(model).GetCenter());
    }

    /// <summary>
    /// The pieces of <paramref name="source"/>, in the model's space, one per direction that gets any triangle;
    /// <paramref name="pieceOf"/> gets, per piece, the index of its direction. A piece takes the material of its
    /// first triangle.
    /// </summary>
    public static List<Piece> Shatter(Source source, ReadOnlySpan<Vector3> directions, List<int> pieceOf)
    {
        var triangles = source.Materials.Length;
        var pieceOfTriangle = new int[triangles];
        var counts = new int[directions.Length];
        var centers = new Vector3[directions.Length];
        var corners = source.Corners;
        for (var t = 0; t < triangles; t++)
        {
            var middle = (corners[t * 3] + corners[t * 3 + 1] + corners[t * 3 + 2]) / 3f;
            var piece = Nearest(directions, middle - source.Center);
            pieceOfTriangle[t] = piece;
            counts[piece]++;
            centers[piece] += middle;
        }

        var pieces = new List<Piece>();
        pieceOf.Clear();
        for (var i = 0; i < directions.Length; i++)
        {
            if (counts[i] > 0)
            {
                var center = centers[i] / counts[i];
                pieces.Add(new Piece(Build(source, pieceOfTriangle, i, counts[i], center), center));
                pieceOf.Add(i);
            }
        }

        return pieces;
    }

    /// <summary>The triangles of <paramref name="piece"/> around <paramref name="center"/>, flat shaded.</summary>
    private static ArrayMesh Build(Source source, int[] pieceOfTriangle, int piece, int count, Vector3 center)
    {
        var vertices = new Vector3[count * 3];
        var normals = new Vector3[count * 3];
        Material? material = null;
        var at = 0;
        for (var t = 0; t < pieceOfTriangle.Length; t++)
        {
            if (pieceOfTriangle[t] != piece)
            {
                continue;
            }

            material ??= source.Materials[t];
            var a = source.Corners[t * 3];
            var b = source.Corners[t * 3 + 1];
            var c = source.Corners[t * 3 + 2];

            // Godot's front faces wind clockwise: the normal is (c - a) x (b - a).
            var normal = (c - a).Cross(b - a).Normalized();
            normal = normal.IsFinite() ? normal : Vector3.Up;
            vertices[at] = a - center;
            vertices[at + 1] = b - center;
            vertices[at + 2] = c - center;
            normals[at] = normal;
            normals[at + 1] = normal;
            normals[at + 2] = normal;
            at += 3;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    private static int Nearest(ReadOnlySpan<Vector3> directions, Vector3 offset)
    {
        var best = 0;
        var bestDot = float.MinValue;
        var unit = offset.LengthSquared() > 1e-12f ? offset.Normalized() : Vector3.Up;
        for (var i = 0; i < directions.Length; i++)
        {
            var dot = unit.Dot(directions[i]);
            if (dot > bestDot)
            {
                best = i;
                bestDot = dot;
            }
        }

        return best;
    }

    /// <summary><paramref name="node"/>'s transform in <paramref name="model"/>'s space, in the tree or not.</summary>
    private static Transform3D ToModel(Node3D model, Node3D node)
    {
        var transform = Transform3D.Identity;
        for (Node? at = node; at != null && at != model; at = at.GetParent())
        {
            if (at is Node3D spatial)
            {
                transform = spatial.Transform * transform;
            }
        }

        return transform;
    }

    private static int[] Sequence(int length)
    {
        var sequence = new int[length];
        for (var i = 0; i < length; i++)
        {
            sequence[i] = i;
        }

        return sequence;
    }

    private static List<MeshInstance3D> Meshes(Node root)
    {
        var meshes = new List<MeshInstance3D>();
        var pending = new Stack<Node>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var node = pending.Pop();
            if (node is MeshInstance3D { Mesh: not null } mesh)
            {
                meshes.Add(mesh);
            }

            foreach (var child in node.GetChildren())
            {
                pending.Push(child);
            }
        }

        return meshes;
    }
}
