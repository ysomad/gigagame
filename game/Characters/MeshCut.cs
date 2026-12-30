using System.Collections.Generic;

using Godot;

namespace Game.Characters;

/// <summary>
/// Cuts a skinned character's meshes down by bone, once at load: a triangle belongs to the bone that moves
/// each of its corners the most. Used to keep only the first-person arm, or to drop the head and arms from
/// the own body seen from inside.
/// </summary>
public static class MeshCut
{
    /// <summary><paramref name="bone"/> and every bone below it.</summary>
    public static HashSet<int> BoneWithChildren(Skeleton3D skeleton, int bone)
    {
        var bones = new HashSet<int>();
        AddWithChildren(skeleton, bone, bones);
        return bones;
    }

    private static void AddWithChildren(Skeleton3D skeleton, int bone, HashSet<int> into)
    {
        if (bone < 0)
        {
            return;
        }

        into.Add(bone);
        foreach (var child in skeleton.GetBoneChildren(bone))
        {
            AddWithChildren(skeleton, child, into);
        }
    }

    /// <summary>
    /// Rebuilds every skinned mesh under <paramref name="root"/> with only the triangles whose corners all
    /// belong to <paramref name="bones"/> (<paramref name="keepInside"/>), or none of them (otherwise).
    /// </summary>
    public static void Keep(Node root, Skeleton3D skeleton, HashSet<int> bones, bool keepInside)
    {
        foreach (var node in root.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var instance = (MeshInstance3D)node;
            if (instance.Mesh is ArrayMesh mesh && instance.Skin != null)
            {
                var overrides = new Material?[mesh.GetSurfaceCount()];
                for (var i = 0; i < overrides.Length; i++)
                {
                    overrides[i] = instance.GetSurfaceOverrideMaterial(i);
                }

                instance.Mesh = CutMesh(mesh, instance.Skin, skeleton, bones, keepInside, out var kept);
                for (var i = 0; i < kept.Count; i++)
                {
                    instance.SetSurfaceOverrideMaterial(i, overrides[kept[i]]);
                }
            }
        }
    }

    private static ArrayMesh CutMesh(
        ArrayMesh mesh, Skin skin, Skeleton3D skeleton, HashSet<int> bones, bool keepInside,
        out List<int> keptSurfaces)
    {
        var cut = new ArrayMesh();
        keptSurfaces = new List<int>();
        for (var surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            var arrays = mesh.SurfaceGetArrays(surface);
            var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var boneIds = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
            var weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var perVertex = vertices.Length > 0 ? boneIds.Length / vertices.Length : 0;
            if (perVertex == 0)
            {
                continue;
            }

            var owners = new Owners(boneIds, weights, perVertex, skin, skeleton, bones);
            var kept = KeptTriangles(indices, vertices.Length, owners, keepInside);
            if (kept.Length == 0)
            {
                continue;
            }

            arrays[(int)Mesh.ArrayType.Index] = kept;
            var flags = perVertex == 8 ? Mesh.ArrayFormat.FlagUse8BoneWeights : 0;
            cut.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, flags);
            cut.SurfaceSetMaterial(cut.GetSurfaceCount() - 1, mesh.SurfaceGetMaterial(surface));
            keptSurfaces.Add(surface);
        }

        return cut;
    }

    private static int[] KeptTriangles(int[] indices, int vertexCount, Owners owners, bool keepInside)
    {
        var count = indices.Length > 0 ? indices.Length : vertexCount;
        var kept = new List<int>(count);
        for (var corner = 0; corner + 2 < count; corner += 3)
        {
            var a = indices.Length > 0 ? indices[corner] : corner;
            var b = indices.Length > 0 ? indices[corner + 1] : corner + 1;
            var c = indices.Length > 0 ? indices[corner + 2] : corner + 2;
            var inside = owners.IsInside(a) && owners.IsInside(b) && owners.IsInside(c);
            var outside = !owners.IsInside(a) && !owners.IsInside(b) && !owners.IsInside(c);
            if (keepInside ? inside : outside)
            {
                kept.Add(a);
                kept.Add(b);
                kept.Add(c);
            }
        }

        return kept.ToArray();
    }

    /// <summary>Which bone moves each vertex the most, and whether it is one of the chosen bones.</summary>
    private readonly struct Owners
    {
        private readonly int[] _bones;
        private readonly float[] _weights;
        private readonly int _perVertex;
        private readonly Skin _skin;
        private readonly Skeleton3D _skeleton;
        private readonly HashSet<int> _chosen;

        public Owners(int[] bones, float[] weights, int perVertex, Skin skin, Skeleton3D skeleton, HashSet<int> chosen)
        {
            _bones = bones;
            _weights = weights;
            _perVertex = perVertex;
            _skin = skin;
            _skeleton = skeleton;
            _chosen = chosen;
        }

        public bool IsInside(int vertex)
        {
            var strongest = vertex * _perVertex;
            for (var i = strongest + 1; i < (vertex + 1) * _perVertex; i++)
            {
                strongest = _weights[i] > _weights[strongest] ? i : strongest;
            }

            var bind = _bones[strongest];
            var bone = _skin.GetBindBone(bind);
            if (bone < 0)
            {
                bone = _skeleton.FindBone(_skin.GetBindName(bind));
            }

            return _chosen.Contains(bone);
        }
    }
}
