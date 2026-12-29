using Game.Assets;
using Game.Combat.Explosions;
using Game.Combat.Weapons;
using Game.Physics;

using System.Collections.Generic;

using Godot;

namespace Game.Client;

/// <summary>
/// A gun blowing up, drawn: the gun's own model breaks apart (<see cref="MeshShatter"/>), each part flying out from
/// the gun's center the way the server sent its fragment (<see cref="GunExplosion.FragmentDirection"/>), glowing hot
/// at first, then bouncing off the map and lying there a while; a small flash and fireball at the center. Drawing
/// only: the server already judged whom the pieces hit.
/// </summary>
public partial class GunBlast : Node3D
{
    /// <summary>Slow enough to follow the parts with the eye; the server's fragments are instant rays.</summary>
    private const float PieceSpeed = 9f;
    private const float PieceLift = 2f;
    private const float PieceSpin = 12f;
    private const float GlowSeconds = 1.2f;
    private const float GlowEnergy = 3f;
    private const float PieceMass = 0.3f;
    private const float MinPieceSize = 0.02f;
    private const float PieceSeconds = 6f;
    private const float ShrinkSeconds = 0.5f;
    private const float FlashSeconds = 0.25f;
    private const float FlashEnergy = 8f;
    private const float FlashRange = 6f;
    private const float FireballSeconds = 0.2f;
    private const float FireballRadius = 0.3f;
    private const float BlastSeconds = FireballSeconds;

    /// <summary>Pieces for a gun that throws none, so something still bursts.</summary>
    private const int FallbackPieces = 8;

    private static readonly Color FireColor = new(1f, 0.55f, 0.15f);

    private readonly List<(RigidBody3D Body, StandardMaterial3D Glow, float Left)> _pieces = new();
    private readonly List<(OmniLight3D Flash, MeshInstance3D Fireball, float Left)> _blasts = new();
    private readonly List<int> _pieceOf = new();

    /// <summary>Each weapon's triangles, read from its model the first time it blows up.</summary>
    private readonly MeshShatter.Source?[] _sources = new MeshShatter.Source?[(int)WeaponCatalog.LastId + 1];
    private StandardMaterial3D? _fireMaterial;

    public override void _Ready()
    {
        TopLevel = true;
        _fireMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = FireColor,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    /// <summary>
    /// Bursts <paramref name="weapon"/> held at <paramref name="gun"/> (world space), its pieces thrown as the
    /// server threw those of the gun of <paramref name="entityId"/>'s life <paramref name="spawnSerial"/>.
    /// </summary>
    public void Burst(WeaponId weapon, Transform3D gun, uint matchSeed, int entityId, byte spawnSerial)
    {
        var stats = WeaponCatalog.Stats(weapon);
        var count = stats.FragmentCount > 0
            ? Mathf.Min(stats.FragmentCount, GunExplosion.MaxFragments)
            : FallbackPieces;
        var directions = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            directions[i] = GunExplosion.FragmentDirection(matchSeed, entityId, spawnSerial, i);
        }

        var source = Source(weapon);
        var pieces = MeshShatter.Shatter(source, directions, _pieceOf);

        // One glow for the whole burst: its pieces cool together, and share a material to draw.
        var glow = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = FireColor with { A = 0.6f },
            EmissionEnabled = true,
            Emission = FireColor,
            EmissionEnergyMultiplier = GlowEnergy,
        };
        for (var i = 0; i < pieces.Count; i++)
        {
            Throw(pieces[i], glow, gun, source.Center, directions[_pieceOf[i]]);
        }

        Flash(gun * source.Center);
    }

    private MeshShatter.Source Source(WeaponId weapon)
    {
        if (_sources[(int)weapon] is { } kept)
        {
            return kept;
        }

        var model = Weapon.Of(weapon).CreateModel();
        var source = MeshShatter.Read(model);
        model.Free();
        _sources[(int)weapon] = source;
        return source;
    }

    public override void _Process(double delta)
    {
        var step = (float)delta;
        for (var i = _pieces.Count - 1; i >= 0; i--)
        {
            var (body, glow, left) = _pieces[i];
            left -= step;
            if (left <= 0f)
            {
                body.QueueFree();
                _pieces.RemoveAt(i);
                continue;
            }

            if (left < ShrinkSeconds)
            {
                body.GetChild<Node3D>(0).Scale = Vector3.One * (left / ShrinkSeconds);
            }

            var hot = Mathf.Clamp(1f - (PieceSeconds - left) / GlowSeconds, 0f, 1f);
            glow.EmissionEnergyMultiplier = GlowEnergy * hot * hot;
            glow.AlbedoColor = FireColor with { A = 0.6f * hot };
            _pieces[i] = (body, glow, left);
        }

        for (var i = _blasts.Count - 1; i >= 0; i--)
        {
            var (flash, fireball, left) = _blasts[i];
            left -= step;
            if (left <= 0f)
            {
                flash.QueueFree();
                fireball.QueueFree();
                _blasts.RemoveAt(i);
                continue;
            }

            // Flash fades over its time; the fireball swells fast, then thins out.
            var age = BlastSeconds - left;
            flash.LightEnergy = FlashEnergy * Mathf.Clamp(1f - age / FlashSeconds, 0f, 1f);
            var grown = Mathf.Clamp(age / FireballSeconds, 0f, 1f);
            fireball.Scale = Vector3.One * Mathf.Lerp(0.1f, FireballRadius, Mathf.Sqrt(grown));
            fireball.Transparency = grown * grown;
            _blasts[i] = (flash, fireball, left);
        }
    }

    private void Throw(
        in MeshShatter.Piece piece, StandardMaterial3D glow, Transform3D gun, Vector3 center, Vector3 direction)
    {
        var size = piece.Mesh.GetAabb().Size.Max(Vector3.One * MinPieceSize);
        var body = new RigidBody3D
        {
            Mass = PieceMass,
            CollisionLayer = 0,
            CollisionMask = CollisionLayers.World,
            ContinuousCd = true,
        };
        body.AddChild(new MeshInstance3D { Mesh = piece.Mesh, MaterialOverlay = glow });
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
        body.GlobalTransform = gun * new Transform3D(Basis.Identity, piece.Center);

        // Out from the gun's center: the server's direction, leaning toward where the part sat on the gun.
        var outward = (gun.Basis * (piece.Center - center)).Normalized();
        var flight = outward.IsFinite() ? (direction * 2f + outward).Normalized() : direction;
        body.LinearVelocity = flight * PieceSpeed + Vector3.Up * PieceLift;
        body.AngularVelocity = new Vector3(direction.Z, direction.X, direction.Y) * PieceSpin;
        _pieces.Add((body, glow, PieceSeconds));
    }

    private void Flash(Vector3 at)
    {
        var flash = new OmniLight3D
        {
            LightColor = FireColor,
            LightEnergy = FlashEnergy,
            OmniRange = FlashRange,
            ShadowEnabled = false,
        };
        var fireball = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 1f, Height = 2f, Material = _fireMaterial },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(flash);
        AddChild(fireball);
        flash.GlobalPosition = at;
        fireball.GlobalPosition = at;
        fireball.Scale = Vector3.One * 0.1f;
        _blasts.Add((flash, fireball, BlastSeconds));
    }
}
