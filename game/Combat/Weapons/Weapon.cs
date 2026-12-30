using Game.Assets;
using Game.Effects;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// One weapon's look, as its <see cref="WeaponDefinition"/> describes it: its scene, placed by eye in the
/// editor, with the model turned to point its barrel at -Z, up +Y, its grip at the origin, at the size its
/// import gives it, and markers for the rear and front sights, the muzzle and, on long guns, the back of the stock.
/// Where the hands sit on it is its <see cref="ViewmodelSetup"/> and <see cref="WorldmodelSetup"/>; how it is
/// animated comes from its <see cref="WeaponType"/>. A missing scene becomes a glowing box of the same length.
/// </summary>
public sealed class Weapon
{
    private static readonly Weapon?[] Loaded = new Weapon?[(int)WeaponCatalog.LastId + 1];

    private const string RearSightMarker = "RearSight";
    private const string FrontSightMarker = "FrontSight";
    private const string MuzzleMarker = "Muzzle";
    private const string StockMarker = "Stock";

    private const float StandInWidth = 0.04f;
    private const float StandInHeight = 0.06f;

    private readonly string _scene;
    private readonly Color _standInColor;
    private bool _markersRead;
    private Vector3 _rearSight;
    private Vector3 _frontSight;
    private Vector3 _muzzle;
    private Vector3? _stock;

    private Weapon(WeaponDefinition definition)
    {
        Type = WeaponType.Of(definition.Family);
        _scene = ModelPaths.GunModel(definition.Id);
        Length = definition.Length;
        _standInColor = definition.StandInColor;
        _rearSight = new Vector3(0f, StandInHeight, 0f);
        _frontSight = new Vector3(0f, StandInHeight, -Length);
        _muzzle = _frontSight;
    }

    /// <summary>What every player spawns with.</summary>
    public static Weapon Loadout => Of(WeaponCatalog.Loadout);

    public WeaponType Type { get; }

    /// <summary>Longest side in meters, checked against the imported model.</summary>
    public float Length { get; }

    /// <summary>Where shots leave the barrel, in the weapon's space.</summary>
    public Vector3 Muzzle
    {
        get
        {
            ReadMarkers();
            return _muzzle;
        }
    }

    /// <summary>The top of the rear sight, in the weapon's space: scoped, it sits on the view axis.</summary>
    public Vector3 RearSight
    {
        get
        {
            ReadMarkers();
            return _rearSight;
        }
    }

    /// <summary>The top of the front sight, in the weapon's space: scoped, it lines up with the rear one.</summary>
    public Vector3 FrontSight
    {
        get
        {
            ReadMarkers();
            return _frontSight;
        }
    }

    /// <summary>
    /// The back of a long gun, in the weapon's space, the point put against the shoulder; null for a weapon held in
    /// one hand.
    /// </summary>
    public Vector3? Stock
    {
        get
        {
            ReadMarkers();
            return _stock;
        }
    }

    public static Weapon Of(WeaponId id) => Loaded[(int)id] ??= new Weapon(WeaponCatalog.Of(id));

    public Node3D CreateModel()
    {
        if (!ResourceLoader.Exists(_scene))
        {
            return StandIn();
        }

        var weapon = GD.Load<PackedScene>(_scene).Instantiate<Node3D>();
        ModelLoader.UseNearestFiltering(weapon);
        ModelLoader.WarnIfSizeOff(_scene, ModelLoader.LongestSide(weapon), Length);
        return weapon;
    }

    private void ReadMarkers()
    {
        if (_markersRead)
        {
            return;
        }

        _markersRead = true;
        if (!ResourceLoader.Exists(_scene))
        {
            return;
        }

        var weapon = GD.Load<PackedScene>(_scene).Instantiate<Node3D>();
        _rearSight = MarkerOr(weapon, RearSightMarker, _rearSight);
        _frontSight = MarkerOr(weapon, FrontSightMarker, _frontSight);
        _muzzle = MarkerOr(weapon, MuzzleMarker, _muzzle);
        _stock = weapon.GetNodeOrNull<Node3D>(StockMarker)?.Position;
        weapon.Free();
    }

    private static Vector3 MarkerOr(Node3D weapon, string name, Vector3 fallback) =>
        weapon.GetNodeOrNull<Node3D>(name)?.Position ?? fallback;

    private Node3D StandIn()
    {
        var box = new Node3D();
        var body = Neon.Box(new Vector3(StandInWidth, StandInHeight, Length), _standInColor, 0.8f);
        body.Position = new Vector3(0f, StandInHeight / 2f, -Length / 2f + 0.05f);
        box.AddChild(body);
        return box;
    }
}
