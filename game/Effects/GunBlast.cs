using Game.Combat.Explosions;
using Game.Combat.Weapons;
using Game.Physics;

using System.Collections.Generic;

using Godot;

namespace Game.Effects;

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
    private const float FlashRangePerRadius = 6f;

    /// <summary>Pieces for a gun that throws none, so something still bursts.</summary>
    private const int FallbackPieces = 8;

    private static readonly Color FireColor = new(1f, 0.55f, 0.15f);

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

        CreateTween().TweenMethod(Callable.From<float>(hot => Cool(glow, hot)), 1f, 0f, GlowSeconds);

        Flash(gun * source.Center, FireballRadius);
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

    /// <summary>The burst's glow at <paramref name="hot"/>, 1 just thrown, 0 cold.</summary>
    private static void Cool(StandardMaterial3D glow, float hot)
    {
        glow.EmissionEnergyMultiplier = GlowEnergy * hot * hot;
        glow.AlbedoColor = FireColor with { A = 0.6f * hot };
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
        var mesh = new MeshInstance3D { Mesh = piece.Mesh, MaterialOverlay = glow };
        body.AddChild(mesh);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
        body.GlobalTransform = gun * new Transform3D(Basis.Identity, piece.Center);

        // Out from the gun's center: the server's direction, leaning toward where the part sat on the gun.
        var outward = (gun.Basis * (piece.Center - center)).Normalized();
        var flight = outward.IsFinite() ? (direction * 2f + outward).Normalized() : direction;
        body.LinearVelocity = flight * PieceSpeed + Vector3.Up * PieceLift;
        body.AngularVelocity = new Vector3(direction.Z, direction.X, direction.Y) * PieceSpin;

        // Lies a while, then shrinks away.
        var tween = body.CreateTween();
        tween.TweenInterval(PieceSeconds - ShrinkSeconds);
        tween.TweenProperty(mesh, Node3D.PropertyName.Scale.ToString(), Vector3.One * 0.01f, ShrinkSeconds);
        tween.TweenCallback(Callable.From(body.QueueFree));
    }

    /// <summary>
    /// A fireball of <paramref name="radius"/> meters and a flash of light at <paramref name="at"/>, the light reaching
    /// farther for a bigger one: a gun going off, or an explosion without a gun.
    /// </summary>
    public void Flash(Vector3 at, float radius)
    {
        var flash = new OmniLight3D
        {
            LightColor = FireColor,
            LightEnergy = FlashEnergy,
            OmniRange = Mathf.Max(FlashRange, radius * FlashRangePerRadius),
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

        // The flash fades over its time; the fireball swells fast, then thins out.
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(flash, OmniLight3D.PropertyName.LightEnergy.ToString(), 0f, FlashSeconds);
        tween.TweenMethod(Callable.From<float>(grown => Swell(fireball, grown, radius)), 0f, 1f, FireballSeconds);
        tween.Chain().TweenCallback(Callable.From(flash.QueueFree));
        tween.TweenCallback(Callable.From(fireball.QueueFree));
    }

    private static void Swell(MeshInstance3D fireball, float grown, float radius)
    {
        fireball.Scale = Vector3.One * Mathf.Lerp(0.1f, radius, Mathf.Sqrt(grown));
        fireball.Transparency = grown * grown;
    }
}
