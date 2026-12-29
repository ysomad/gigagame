using Game.Combat;

using Godot;

namespace Game.Client;

/// <summary>
/// Muzzle flash, tracers and hit sparks for shots, own and others', from pools made once. A tracer is a
/// streak of light that flies from the muzzle to where the shot stopped: a strip that always turns its
/// full width to the camera (turned in its shader, so it never thins to a line seen end on), bright at the
/// head and fading to nothing at the tail, added onto the frame. It is never lit, casts no shadow and hides
/// nothing behind it, but walls hide it. Never thinner than <see cref="MinWidthRadians"/> on screen, so a
/// far one does not flicker. It fades in over its first meters, so the near end never flashes in the face.
/// A shot that stopped on something sparks there as the tracer arrives.
/// </summary>
public partial class ShotEffects : Node3D
{
    /// <summary>Enough for a shotgun blast or two at once.</summary>
    private const int Tracers = 32;
    private const float TracerLength = 1.5f;
    private const float TracerWidth = 0.012f;

    /// <summary>Half the narrowest a tracer is drawn, as an angle seen from the camera.</summary>
    private const float MinWidthRadians = 0.0012f;

    private const float TracerSpeed = 400f;
    private const float FadeInDistance = 3f;
    private const float TracerEnergy = 4f;
    private const float FlashSeconds = 0.05f;
    private const float SparkSeconds = 0.09f;
    private const float SparkSize = 0.25f;
    private const float SparkEnergy = 6f;

    /// <summary>Half the smallest a spark is drawn, as an angle from the camera: a far hit still shows.</summary>
    private const float MinSparkRadians = 0.006f;

    /// <summary>Sparks sit this far off the surface toward the shooter, so the wall does not cut them.</summary>
    private const float SparkLift = 0.05f;

    /// <summary>Tracers are placed in their shader in world space; this box keeps them from being culled.</summary>
    private const float CullSize = 1000f;

    private static readonly Color TracerColor = new(1f, 0.85f, 0.55f);
    private static readonly StringName TailParameter = "tail";
    private static readonly StringName HeadParameter = "head";
    private static readonly StringName FadeParameter = "fade";

    private const string TracerShader = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

        uniform vec3 color : source_color;
        uniform float energy;
        uniform float width;
        uniform float min_width_radians;
        instance uniform vec3 tail;
        instance uniform vec3 head;
        instance uniform float fade;

        varying float along;
        varying float across;

        void vertex() {
            // The quad's y runs tail (-0.5) to head (0.5), its x across.
            along = VERTEX.y + 0.5;
            across = VERTEX.x * 2.0;
            vec3 point = mix(tail, head, along);
            vec3 axis = head - tail;
            vec3 to_camera = CAMERA_POSITION_WORLD - point;
            vec3 side = cross(axis, to_camera);
            side = length(side) > 1e-6 ? normalize(side) : vec3(0.0, 1.0, 0.0);
            float half_width = max(width * 0.5, length(to_camera) * min_width_radians);
            vec3 world = point + side * half_width * across;
            POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
        }

        void fragment() {
            float edge = 1.0 - abs(across);
            ALBEDO = color * energy;
            ALPHA = clamp(along * along * edge * edge * fade, 0.0, 1.0);
        }
        """;

    private readonly MeshInstance3D[] _tracers = new MeshInstance3D[Tracers];
    private readonly Vector3[] _from = new Vector3[Tracers];
    private readonly Vector3[] _direction = new Vector3[Tracers];
    private readonly float[] _travel = new float[Tracers];
    private readonly float[] _distance = new float[Tracers];
    private readonly bool[] _sparkPending = new bool[Tracers];
    private readonly MeshInstance3D[] _sparks = new MeshInstance3D[Tracers];
    private readonly float[] _sparkLeft = new float[Tracers];
    private readonly float[] _sparkScale = new float[Tracers];
    private readonly OmniLight3D _flash = new()
    {
        LightColor = new Color(1f, 0.8f, 0.4f),
        OmniRange = 4f,
        ShadowEnabled = false,
        Visible = false,
    };
    private int _next;
    private float _flashLeft;

    public override void _Ready()
    {
        TopLevel = true;
        AddChild(_flash);
        var tracerMaterial = new ShaderMaterial { Shader = new Shader { Code = TracerShader } };
        tracerMaterial.SetShaderParameter("color", TracerColor);
        tracerMaterial.SetShaderParameter("energy", TracerEnergy);
        tracerMaterial.SetShaderParameter("width", TracerWidth);
        tracerMaterial.SetShaderParameter("min_width_radians", MinWidthRadians);
        var tracerMesh = new QuadMesh { Size = Vector2.One };
        var sparkMesh = new QuadMesh { Size = Vector2.One * SparkSize, Material = SparkMaterial() };
        var cull = new Aabb(-Vector3.One * CullSize / 2f, Vector3.One * CullSize);
        for (var i = 0; i < Tracers; i++)
        {
            _tracers[i] = new MeshInstance3D
            {
                Mesh = tracerMesh,
                MaterialOverride = tracerMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = cull,
                Visible = false,
            };
            AddChild(_tracers[i]);
            _sparks[i] = new MeshInstance3D
            {
                Mesh = sparkMesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(_sparks[i]);
        }
    }

    /// <summary>
    /// A shot from <paramref name="muzzle"/> that stopped at <paramref name="end"/>, as drawn: flash, tracer,
    /// and a spark at the end unless the shot ran its whole <paramref name="range"/>.
    /// </summary>
    public void Fire(Vector3 muzzle, Vector3 end, float range)
    {
        _flash.GlobalPosition = muzzle;
        _flash.Visible = true;
        _flashLeft = FlashSeconds;
        var distance = muzzle.DistanceTo(end);
        if (distance < Mathf.Epsilon)
        {
            return;
        }

        var index = _next;
        _next = (_next + 1) % Tracers;
        _from[index] = muzzle;
        _direction[index] = (end - muzzle) / distance;
        _travel[index] = 0f;
        _distance[index] = distance;
        _sparkPending[index] = distance < range * 0.99f;
        _tracers[index].Visible = true;
        Place(index);
    }

    public override void _Process(double delta)
    {
        var seconds = (float)delta;
        _flashLeft -= seconds;
        _flash.Visible = _flashLeft > 0f;
        for (var i = 0; i < Tracers; i++)
        {
            MoveTracer(i, seconds);
            FadeSpark(i, seconds);
        }
    }

    /// <summary>The head flies to the end, then the tail follows it in; the spark starts as the head lands.</summary>
    private void MoveTracer(int index, float delta)
    {
        if (!_tracers[index].Visible)
        {
            return;
        }

        _travel[index] += TracerSpeed * delta;
        if (_sparkPending[index] && _travel[index] >= _distance[index])
        {
            _sparkPending[index] = false;
            Spark(index);
        }

        if (_travel[index] >= _distance[index] + TracerLength)
        {
            _tracers[index].Visible = false;
            return;
        }

        Place(index);
    }

    private void Place(int index)
    {
        var travel = _travel[index];
        var head = Mathf.Min(travel, _distance[index]);
        var tail = Mathf.Clamp(travel - TracerLength, 0f, head);
        var tracer = _tracers[index];
        tracer.SetInstanceShaderParameter(TailParameter, _from[index] + _direction[index] * tail);
        tracer.SetInstanceShaderParameter(HeadParameter, _from[index] + _direction[index] * head);
        tracer.SetInstanceShaderParameter(FadeParameter, Mathf.Clamp(travel / FadeInDistance, 0f, 1f));
    }

    private void Spark(int index)
    {
        var spark = _sparks[index];
        spark.GlobalPosition = _from[index] + _direction[index] * (_distance[index] - SparkLift);
        var camera = GetViewport().GetCamera3D();
        var seen = camera != null ? camera.GlobalPosition.DistanceTo(spark.GlobalPosition) : 0f;
        _sparkScale[index] = Mathf.Max(1f, seen * MinSparkRadians * 2f / SparkSize);
        spark.Scale = Vector3.One * _sparkScale[index];
        spark.Visible = true;
        _sparkLeft[index] = SparkSeconds;
    }

    /// <summary>A spark shrinks away over <see cref="SparkSeconds"/>.</summary>
    private void FadeSpark(int index, float delta)
    {
        var spark = _sparks[index];
        if (!spark.Visible)
        {
            return;
        }

        _sparkLeft[index] -= delta;
        spark.Visible = _sparkLeft[index] > 0f;
        spark.Scale = Vector3.One * (_sparkScale[index] * Mathf.Max(_sparkLeft[index] / SparkSeconds, 0.01f));
    }

    /// <summary>A soft round dot that faces the camera, unlit, added onto the frame.</summary>
    private static StandardMaterial3D SparkMaterial()
    {
        var gradient = new Gradient();
        gradient.SetColor(0, Colors.White);
        gradient.SetColor(1, new Color(1f, 1f, 1f, 0f));
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            DisableReceiveShadows = true,
            AlbedoColor = new Color(
                TracerColor.R * SparkEnergy, TracerColor.G * SparkEnergy, TracerColor.B * SparkEnergy),
            AlbedoTexture = new GradientTexture2D
            {
                Gradient = gradient,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(0.5f, 0f),
            },
        };
    }
}
