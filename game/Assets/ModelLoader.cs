using Godot;

namespace Game.Assets;

/// <summary>Loads imported models and their clips, with nearest filtering, or null if not imported.</summary>
public static class ModelLoader
{
    private const float SizeTolerance = 0.1f;

    private static AnimationLibrary? _animations;
    private static bool _animationsTried;

    /// <summary>An imported scene; null when the file is not imported.</summary>
    public static Node3D? TryLoad(string path)
    {
        if (!ResourceLoader.Exists(path))
        {
            return null;
        }

        var model = GD.Load(path) is PackedScene scene ? scene.Instantiate<Node3D>() : null;
        if (model != null)
        {
            UseNearestFiltering(model);
        }

        return model;
    }

    /// <summary>
    /// The character clips of every file in <see cref="ModelPaths.Animations"/>, merged into one library,
    /// loaded once and shared by every player; null if none is imported.
    /// </summary>
    public static AnimationLibrary? Animations()
    {
        if (_animationsTried)
        {
            return _animations;
        }

        _animationsTried = true;
        foreach (var path in ModelPaths.Animations)
        {
            var library = LoadLibrary(path);
            if (library == null)
            {
                continue;
            }

            if (_animations == null)
            {
                _animations = library;
                continue;
            }

            foreach (var name in library.GetAnimationList())
            {
                if (!_animations.HasAnimation(name))
                {
                    _animations.AddAnimation(name, library.GetAnimation(name));
                }
            }
        }

        if (_animations != null)
        {
            var kick = KickClip.Build(_animations);
            if (kick != null)
            {
                _animations.AddAnimation(ModelPaths.StrikeClip, kick);
            }

            WarnMissing(_animations);
            LoopHeldClips(_animations);
        }

        return _animations;
    }

    /// <summary>
    /// An <c>AnimationPlayer</c> with the shared clips (<see cref="Animations"/>) under <paramref name="model"/>,
    /// the character scene; null when no clips are imported.
    /// </summary>
    public static AnimationPlayer? AddAnimations(Node3D model)
    {
        var library = Animations();
        if (library == null)
        {
            return null;
        }

        // Its root is the model; the clips' %GeneralSkeleton tracks find the renamed skeleton under it.
        var player = new AnimationPlayer();
        model.AddChild(player);
        player.AddAnimationLibrary(string.Empty, library);
        return player;
    }

    private static AnimationLibrary? LoadLibrary(string path)
    {
        var source = TryLoad(path);
        if (source == null)
        {
            return null;
        }

        var found = source.FindChildren("*", nameof(AnimationPlayer), true, false);
        var library = found.Count > 0 ? ((AnimationPlayer)found[0]).GetAnimationLibrary(string.Empty) : null;
        source.Free();
        return library;
    }

    private static void LoopHeldClips(AnimationLibrary library)
    {
        foreach (var name in ModelPaths.HeldClips)
        {
            if (library.HasAnimation(name))
            {
                library.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
            }
        }
    }

    private static void WarnMissing(AnimationLibrary library)
    {
        foreach (var name in ModelPaths.UsedClips)
        {
            if (!library.HasAnimation(name))
            {
                GD.PushWarning("Animation clip not found: ", name);
            }
        }
    }

    /// <summary>The box around everything drawn under <paramref name="root"/>, in its own space.</summary>
    public static Aabb Bounds(Node3D root)
    {
        var box = new Aabb();
        var first = true;
        foreach (var node in root.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var mesh = (MeshInstance3D)node;
            var meshBox = TransformTo(root, mesh) * mesh.GetAabb();
            box = first ? meshBox : box.Merge(meshBox);
            first = false;
        }

        return box;
    }

    public static float LongestSide(Node3D model)
    {
        var size = Bounds(model).Size;
        return Mathf.Max(size.X, Mathf.Max(size.Y, size.Z));
    }

    /// <summary>
    /// Models are drawn at the size their file has, never scaled in code. One whose size is off by more
    /// than a tenth is warned about, to be fixed in the file or its import settings.
    /// </summary>
    public static void WarnIfSizeOff(string path, float meters, float expected)
    {
        if (Mathf.Abs(meters - expected) > expected * SizeTolerance)
        {
            GD.PushWarning($"Model {path} is {meters:0.###} m, expected about {expected:0.###} m.");
        }
    }

    /// <summary>Puts the model under a pivot turned by <paramref name="rotation"/> (radians).</summary>
    public static Node3D Turned(Node3D model, Vector3 rotation)
    {
        var pivot = new Node3D();
        model.Rotation = rotation;
        pivot.AddChild(model);
        return pivot;
    }

    /// <summary>From <paramref name="node"/>'s space to <paramref name="root"/>'s, without the scene tree.</summary>
    private static Transform3D TransformTo(Node3D root, Node3D node)
    {
        var transform = Transform3D.Identity;
        for (Node? current = node; current != null && current != root; current = current.GetParent())
        {
            if (current is Node3D spatial)
            {
                transform = spatial.Transform * transform;
            }
        }

        return transform;
    }

    /// <summary>The first skeleton anywhere under <paramref name="root"/>; null when it has none.</summary>
    public static Skeleton3D? FindSkeleton(Node root)
    {
        var found = root.FindChildren("*", nameof(Skeleton3D), true, false);
        return found.Count > 0 ? (Skeleton3D)found[0] : null;
    }

    /// <summary>Sets how every mesh under <paramref name="root"/> casts shadows.</summary>
    public static void SetShadowCasting(Node root, GeometryInstance3D.ShadowCastingSetting shadow)
    {
        foreach (var node in root.FindChildren("*", nameof(GeometryInstance3D), true, false))
        {
            ((GeometryInstance3D)node).CastShadow = shadow;
        }
    }

    /// <summary>
    /// The saved transform of the node at <paramref name="path"/> from a scene's root (identity when left as is), or
    /// null when the scene has no such node of its own: read without making the scene's nodes.
    /// </summary>
    public static Transform3D? SavedTransform(SceneState state, string path)
    {
        if (SavedNode(state, path) is not { } node)
        {
            return null;
        }

        return SavedProperty(state, node, Node3D.PropertyName.Transform)?.AsTransform3D() ?? Transform3D.Identity;
    }

    /// <summary>
    /// A number saved on the scene's root, <paramref name="fallback"/> when left as is: read without making the scene's
    /// nodes.
    /// </summary>
    public static float SavedRootNumber(SceneState state, StringName property, float fallback = 0f) =>
        SavedProperty(state, 0, property)?.AsSingle() ?? fallback;

    private static int? SavedNode(SceneState state, string path)
    {
        for (var node = 0; node < state.GetNodeCount(); node++)
        {
            if (state.GetNodePath(node).ToString().TrimPrefix("./") == path)
            {
                return node;
            }
        }

        return null;
    }

    private static Variant? SavedProperty(SceneState state, int node, StringName name)
    {
        for (var property = 0; property < state.GetNodePropertyCount(node); property++)
        {
            if (state.GetNodePropertyName(node, property) == name)
            {
                return state.GetNodePropertyValue(node, property);
            }
        }

        return null;
    }

    /// <summary>
    /// Editor only: drops the bone gizmo the editor draws over <paramref name="skeleton"/>; call it each frame, as the
    /// editor puts it back. The pose the gizmo draws is the one before the IK, so it only gets in the way.
    /// </summary>
    public static void HideBones(Skeleton3D? skeleton)
    {
        if (skeleton != null && Engine.IsEditorHint() && skeleton.GetGizmos().Count > 0)
        {
            skeleton.ClearGizmos();
        }
    }

    /// <summary>
    /// Holds <paramref name="clip"/> <paramref name="fraction"/> of the way through (0 its first frame, 1 its last):
    /// the pose shows without playing.
    /// </summary>
    public static void FreezeAt(AnimationPlayer animations, StringName clip, float fraction)
    {
        animations.Play(clip);
        animations.Seek(Mathf.Clamp(fraction, 0f, 1f) * animations.GetAnimation(clip).Length, true);
        animations.Pause();
    }

    /// <summary>
    /// Editor only: frees every node under <paramref name="root"/> its scene does not save, what a preview added, out
    /// of the tree at once so a new preview does not find the stale one.
    /// </summary>
    public static void FreeUnsaved(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            if (child.Owner == null)
            {
                root.RemoveChild(child);
                child.QueueFree();
            }
            else
            {
                FreeUnsaved(child);
            }
        }
    }

    public static void UseNearestFiltering(Node3D model)
    {
        foreach (var node in model.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var mesh = (MeshInstance3D)node;
            for (var i = 0; i < mesh.GetSurfaceOverrideMaterialCount(); i++)
            {
                if (mesh.Mesh?.SurfaceGetMaterial(i) is BaseMaterial3D material)
                {
                    var copy = (BaseMaterial3D)material.Duplicate();
                    copy.TextureFilter = BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps;
                    mesh.SetSurfaceOverrideMaterial(i, copy);
                }
            }
        }
    }

    /// <summary>
    /// Colors the character's body material (<see cref="ModelPaths.BodyMaterial"/>) under
    /// <paramref name="root"/>, on its own copies; the joints keep theirs.
    /// </summary>
    public static void PaintBody(Node root, Color body)
    {
        foreach (var node in root.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var mesh = (MeshInstance3D)node;
            for (var i = 0; i < mesh.GetSurfaceOverrideMaterialCount(); i++)
            {
                if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D { ResourceName: ModelPaths.BodyMaterial } source)
                {
                    var painted = (BaseMaterial3D)source.Duplicate();
                    painted.AlbedoColor = body;
                    mesh.SetSurfaceOverrideMaterial(i, painted);
                }
            }
        }
    }
}
