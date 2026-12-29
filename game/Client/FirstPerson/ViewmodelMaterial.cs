using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// Draws the own weapon and arm in the main frame with their own vertical field of view, in front of the
/// world, so they never sink into walls and look the same at any world FOV. Same frame, so the same
/// anti-aliasing, lights, shadows and fog as the world. Lighting uses the true position near the eye;
/// only where it lands on screen and its depth change: depth is squeezed toward the near plane.
/// Imported materials are rebuilt as this shader at load, keeping their color, texture and emission.
/// </summary>
public static class ViewmodelMaterial
{
    private const string FovParameter = "viewmodel_fov";

    /// <summary>On each material made here: the imported one it was made from, so the editor can put it back.</summary>
    private static readonly StringName SourceMeta = "viewmodel_source";

    private const string Code = """
        shader_type spatial;
        render_mode cull_back, depth_draw_opaque;

        // The part of the depth range the viewmodel keeps, next to the near plane.
        const float DEPTH_KEPT = 0.01;

        // A fill light up and left of the eye, a little behind, in view space: lights the faces turned to the
        // eye. In the shader, not an OmniLight3D: a light at the camera costs Forward+ about 1 ms a frame at
        // 1440p, as every pixel on screen walks it in its light list.
        const vec3 FILL_POSITION = vec3(-0.35, 0.3, 0.15);
        const float FILL_ENERGY = 0.8;
        const float FILL_RANGE = 2.0;

        global uniform float viewmodel_fov;
        uniform vec4 albedo : source_color = vec4(1.0);
        uniform sampler2D albedo_texture : source_color, filter_nearest_mipmap, hint_default_white;
        uniform bool use_vertex_color = false;
        uniform vec3 uv_scale = vec3(1.0);
        uniform vec3 uv_offset = vec3(0.0);
        uniform float roughness = 1.0;
        uniform float metallic = 0.0;
        uniform float specular = 0.5;
        uniform vec3 emission : source_color = vec3(0.0);

        // Godot's omni light with attenuation 1: its falloff, Lambert diffuse and GGX specular.
        vec3 fill(vec3 vertex, vec3 normal, vec3 albedo_color) {
            vec3 to_light = FILL_POSITION - vertex;
            float reach = max(length(to_light), 0.0001);
            float falloff = reach / FILL_RANGE;
            falloff *= falloff;
            falloff = max(1.0 - falloff * falloff, 0.0);
            vec3 light_dir = to_light / reach;
            float n_dot_l = max(dot(normal, light_dir), 0.0);
            vec3 view_dir = normalize(-vertex);
            float n_dot_v = max(dot(normal, view_dir), 0.0001);
            float n_dot_h = max(dot(normal, normalize(light_dir + view_dir)), 0.0);
            float alpha = roughness * roughness;
            float alpha2 = alpha * alpha;
            float spread = n_dot_h * n_dot_h * (alpha2 - 1.0) + 1.0;
            float distribution = alpha2 / (PI * spread * spread);
            float visibility = 0.5 / (n_dot_l * (n_dot_v * (1.0 - alpha) + alpha)
                + n_dot_v * (n_dot_l * (1.0 - alpha) + alpha) + 0.0001);
            vec3 f0 = mix(vec3(0.16 * specular * specular), albedo_color, metallic);
            vec3 diffuse = albedo_color * (1.0 - metallic);
            vec3 shine = f0 * distribution * visibility * PI;
            return FILL_ENERGY * falloff * falloff / reach * n_dot_l * (diffuse + shine);
        }

        void vertex() {
            UV = UV * uv_scale.xy + uv_offset.xy;
            // Zoom the camera's own projection: keeps its aspect and the renderer's axis flips.
            float zoom = 1.0 / tan(radians(viewmodel_fov) * 0.5) / abs(PROJECTION_MATRIX[1][1]);
            mat4 projection = PROJECTION_MATRIX;
            projection[0][0] *= zoom;
            projection[1][1] *= zoom;
            POSITION = projection * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
            // Reversed depth: w is the near plane. Closer than it lands on it instead of being cut off.
            POSITION.z = min(mix(POSITION.w, POSITION.z, DEPTH_KEPT), POSITION.w);
        }

        void fragment() {
            vec4 color = albedo * texture(albedo_texture, UV);
            if (use_vertex_color) {
                color *= COLOR;
            }
            ALBEDO = color.rgb;
            ROUGHNESS = roughness;
            METALLIC = metallic;
            SPECULAR = specular;
            EMISSION = emission + fill(VERTEX, NORMAL, color.rgb);
        }
        """;

    private static Shader? _shader;

    /// <summary>Vertical field of view in degrees, as last set.</summary>
    public static float Fov { get; private set; } = 70f;

    public static void SetFov(float degrees)
    {
        Fov = degrees;
        EnsureShader();
        RenderingServer.GlobalShaderParameterSet(FovParameter, degrees);
    }

    /// <summary>Rebuilds every standard material drawn under <paramref name="root"/> as the viewmodel shader.</summary>
    public static void Apply(Node root)
    {
        foreach (var node in root.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var mesh = (MeshInstance3D)node;
            if (mesh.MaterialOverride is BaseMaterial3D whole)
            {
                mesh.MaterialOverride = From(whole);
                continue;
            }

            for (var i = 0; i < mesh.GetSurfaceOverrideMaterialCount(); i++)
            {
                if (mesh.GetActiveMaterial(i) is BaseMaterial3D surface)
                {
                    mesh.SetSurfaceOverrideMaterial(i, From(surface));
                }
            }
        }
    }

    /// <summary>Puts back the imported materials <see cref="Apply"/> replaced under <paramref name="root"/>.</summary>
    public static void Remove(Node root)
    {
        foreach (var node in root.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var mesh = (MeshInstance3D)node;
            if (mesh.MaterialOverride is ShaderMaterial whole && whole.HasMeta(SourceMeta))
            {
                mesh.MaterialOverride = whole.GetMeta(SourceMeta).As<Material>();
                continue;
            }

            for (var i = 0; i < mesh.GetSurfaceOverrideMaterialCount(); i++)
            {
                if (mesh.GetSurfaceOverrideMaterial(i) is ShaderMaterial surface && surface.HasMeta(SourceMeta))
                {
                    mesh.SetSurfaceOverrideMaterial(i, surface.GetMeta(SourceMeta).As<Material>());
                }
            }
        }
    }

    /// <summary>
    /// Where the main camera draws <paramref name="point"/>, a viewmodel point in world space, at the same
    /// depth: the two fields of view differ, so it is elsewhere in the world (the muzzle, for a tracer).
    /// </summary>
    public static Vector3 SeenByMain(Camera3D main, Vector3 point)
    {
        var view = main.GlobalTransform.AffineInverse() * point;
        var zoom = 1f / Mathf.Tan(Mathf.DegToRad(Fov) * 0.5f) / Mathf.Abs(main.GetCameraProjection().Y.Y);
        view.X *= zoom;
        view.Y *= zoom;
        return main.GlobalTransform * view;
    }

    private static ShaderMaterial From(BaseMaterial3D source)
    {
        var material = new ShaderMaterial { Shader = EnsureShader() };
        material.SetShaderParameter("albedo", source.AlbedoColor);
        if (source.AlbedoTexture != null)
        {
            material.SetShaderParameter("albedo_texture", source.AlbedoTexture);
        }

        material.SetShaderParameter("use_vertex_color", source.VertexColorUseAsAlbedo);
        material.SetShaderParameter("uv_scale", source.Uv1Scale);
        material.SetShaderParameter("uv_offset", source.Uv1Offset);
        material.SetShaderParameter("roughness", source.Roughness);
        material.SetShaderParameter("metallic", source.Metallic);
        material.SetShaderParameter("specular", source.MetallicSpecular);
        var emission = source.EmissionEnabled ? source.Emission * source.EmissionEnergyMultiplier : Colors.Black;
        material.SetShaderParameter("emission", new Vector3(emission.R, emission.G, emission.B));
        material.SetMeta(SourceMeta, source);
        return material;
    }

    /// <summary>The global field-of-view parameter must exist before the shader that reads it compiles.</summary>
    private static Shader EnsureShader()
    {
        if (_shader == null)
        {
            RenderingServer.GlobalShaderParameterAdd(
                FovParameter, RenderingServer.GlobalShaderParameterType.Float, Fov);
            _shader = new Shader { Code = Code };
        }

        return _shader;
    }
}
