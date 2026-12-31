using Game.Combat.Projectiles;

using Godot;

namespace Game.Effects;

/// <summary>
/// Draws the projectiles <see cref="ProjectileTracks"/> holds: a glowing slug lighting its way, turned along its
/// flight, from pools made once. An own shot starts at the drawn muzzle and slides onto its true line over its first
/// moment, since its line starts at the eye.
/// </summary>
public partial class ProjectileViews : Node3D
{
    private const float BodyWidth = 0.09f;
    private const float BodyLength = 0.45f;
    private const float BodyGlow = 3f;
    private const float LightEnergy = 2f;
    private const float LightRange = 4f;

    /// <summary>Seconds an own shot takes to slide from the muzzle onto its line.</summary>
    private const float MuzzleBlendSeconds = 0.15f;

    private static readonly Color GlowColor = new(1f, 0.6f, 0.2f);

    private readonly Node3D[] _bodies = new Node3D[ProjectileTracks.Capacity];
    private readonly Vector3[] _muzzleOffsets = new Vector3[ProjectileTracks.Capacity];
    private readonly float[] _muzzleLeft = new float[ProjectileTracks.Capacity];

    public override void _Ready()
    {
        TopLevel = true;
        for (var i = 0; i < _bodies.Length; i++)
        {
            var body = new Node3D { Visible = false };
            var slug = Neon.Box(new Vector3(BodyWidth, BodyWidth, BodyLength), GlowColor, BodyGlow);
            slug.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            body.AddChild(slug);
            body.AddChild(new OmniLight3D
            {
                LightColor = GlowColor,
                LightEnergy = LightEnergy,
                OmniRange = LightRange,
                ShadowEnabled = false,
            });
            _bodies[i] = body;
            AddChild(body);
        }
    }

    /// <summary>Track <paramref name="index"/> is an own shot leaving the muzzle, this far from its line.</summary>
    public void StartAtMuzzle(int index, Vector3 offset)
    {
        _muzzleOffsets[index] = offset;
        _muzzleLeft[index] = MuzzleBlendSeconds;
    }

    /// <summary>Every track where it is at <paramref name="time"/> (server ticks).</summary>
    public void Show(ProjectileTracks tracks, double time, float delta)
    {
        for (var i = 0; i < _bodies.Length; i++)
        {
            var body = _bodies[i];
            if (!tracks.TryGetPosition(i, time, out var position))
            {
                body.Visible = false;
                _muzzleLeft[i] = 0f;
                continue;
            }

            _muzzleLeft[i] = Mathf.Max(0f, _muzzleLeft[i] - delta);
            var direction = tracks.ProjectileAt(i).Direction;
            var up = Mathf.Abs(direction.Y) > 0.99f ? Vector3.Right : Vector3.Up;
            position += _muzzleOffsets[i] * (_muzzleLeft[i] / MuzzleBlendSeconds);
            body.GlobalTransform = new Transform3D(Basis.LookingAt(direction, up), position);
            body.Visible = true;
        }
    }
}
