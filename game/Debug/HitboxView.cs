using Game.Assets;
using Game.Client;
using Game.Combat;
using Game.Combat.Hits;
using Game.Simulation;
using Game.Simulation.Poses;

using System;

using Godot;

namespace Game.Debug;

/// <summary>
/// Debug builds only. F5 shows the hitboxes of the other players where they are drawn: the capsules of
/// <see cref="Hitboxes"/> in each player's pose and body, colored by body part. Only reads; the capsules are made once
/// and moved each frame.
/// </summary>
public partial class HitboxView : Node3D
{
    /// <summary>Lengths closer than this keep the capsule's mesh as it is.</summary>
    private const float RebuildLength = 0.001f;

    private readonly ClientSession _session;
    private readonly PlayerState[] _others = new PlayerState[MatchLimits.MaxPlayers];
    private static readonly BodyId[] Bodies = Enum.GetValues<BodyId>();

    /// <summary>Per player, per body: that body's capsules, shown for the body the player plays as.</summary>
    private readonly MeshInstance3D[][][] _capsules = new MeshInstance3D[MatchLimits.MaxPlayers][][];

    public HitboxView(ClientSession session)
    {
        _session = session;
    }

    public override void _Ready()
    {
        Visible = false;
        for (var player = 0; player < _capsules.Length; player++)
        {
            _capsules[player] = new MeshInstance3D[Bodies.Length][];
            foreach (var body in Bodies)
            {
                var bank = PoseBank.For(body);
                var capsules = new MeshInstance3D[bank.CapsuleCount];
                for (var i = 0; i < bank.CapsuleCount; i++)
                {
                    capsules[i] = Capsule(bank.Radius(i), Hitbox.ColorOf(bank.Part(i)));
                }

                _capsules[player][(int)body] = capsules;
            }
        }
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (inputEvent is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F5 })
        {
            Visible = !Visible;
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        var count = _session.GetDrawnOtherPlayers(_others);
        Span<Vector3> ends = stackalloc Vector3[PoseBank.MaxCapsules * 2];
        for (var player = 0; player < _capsules.Length; player++)
        {
            var alive = player < count && _others[player].IsAlive;
            if (alive)
            {
                Hitboxes.Capsules(_others[player], ends);
            }

            foreach (var body in Bodies)
            {
                Show(_capsules[player][(int)body], alive && _others[player].Body == body, ends);
            }
        }
    }

    private static void Show(MeshInstance3D[] capsules, bool shown, ReadOnlySpan<Vector3> ends)
    {
        for (var i = 0; i < capsules.Length; i++)
        {
            capsules[i].Visible = shown;
            if (shown)
            {
                Place(capsules[i], ends[i * 2], ends[i * 2 + 1]);
            }
        }
    }

    /// <summary>Stands the capsule's mesh between both ends of its axis.</summary>
    private static void Place(MeshInstance3D capsule, Vector3 start, Vector3 end)
    {
        var mesh = (CapsuleMesh)capsule.Mesh;
        var axis = end - start;
        var height = axis.Length() + mesh.Radius * 2f;
        if (Mathf.Abs(mesh.Height - height) > RebuildLength)
        {
            mesh.Height = height;
        }

        var up = axis.Length() > 1e-6f ? axis.Normalized() : Vector3.Up;
        var side = Mathf.Abs(up.Dot(Vector3.Forward)) < 0.99f ? up.Cross(Vector3.Forward).Normalized() : Vector3.Right;
        var basis = new Basis(side, up, side.Cross(up));
        capsule.GlobalTransform = new Transform3D(basis, (start + end) / 2f);
    }

    private MeshInstance3D Capsule(float radius, Color color)
    {
        var capsule = new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = radius, Height = radius * 2f, RadialSegments = 12, Rings = 4 },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = color,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        };
        AddChild(capsule);
        return capsule;
    }
}
