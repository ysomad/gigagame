using Game.Assets;

using System;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// A family of weapons animated alike: the character's clips and the first-person motion. Where the hands sit on each
/// gun is the gun's own (<see cref="ViewmodelSetup"/>, <see cref="WorldmodelSetup"/>). A <see cref="Weapon"/> adds its
/// own model; which family a weapon is comes from <see cref="WeaponCatalog"/>.
/// </summary>
public sealed class WeaponType
{
    public static readonly WeaponType Pistol = new(
        WeaponFamily.Pistol,
        "Pistol",
        ModelPaths.PistolIdleClip,
        ModelPaths.PistolAimClip,
        ModelPaths.PistolReloadClip);

    /// <summary>
    /// Assault rifles and the bullpup. The animation library has pistol clips only, so they are held with those: every
    /// type plays the same clips, which the hitbox poses (<see cref="Simulation.Poses.PoseBank"/>) are baked from.
    /// </summary>
    public static readonly WeaponType Rifle = new(
        WeaponFamily.Rifle,
        "Rifle",
        ModelPaths.PistolIdleClip,
        ModelPaths.PistolAimClip,
        ModelPaths.PistolReloadClip);

    public static readonly WeaponType Smg = new(
        WeaponFamily.Smg,
        "Smg",
        ModelPaths.PistolIdleClip,
        ModelPaths.PistolAimClip,
        ModelPaths.PistolReloadClip);

    public static readonly WeaponType Shotgun = new(
        WeaponFamily.Shotgun,
        "Shotgun",
        ModelPaths.PistolIdleClip,
        ModelPaths.PistolAimClip,
        ModelPaths.PistolReloadClip);

    public static readonly WeaponType Sniper = new(
        WeaponFamily.Sniper,
        "Sniper",
        ModelPaths.PistolIdleClip,
        ModelPaths.PistolAimClip,
        ModelPaths.PistolReloadClip);

    private static readonly WeaponType[] All = { Pistol, Smg, Rifle, Shotgun, Sniper };

    private WeaponType(
        WeaponFamily family,
        string name,
        string idleClip,
        string aimClip,
        string reloadClip)
    {
        Family = family;
        Name = name;
        IdleClip = idleClip;
        AimClip = aimClip;
        ReloadClip = reloadClip;
    }

    public WeaponFamily Family { get; }

    /// <summary>Its name, as written in scenes.</summary>
    public string Name { get; }

    /// <summary>Held at rest; its first frame also shapes the fingers around the grip.</summary>
    public StringName IdleClip { get; }

    public StringName AimClip { get; }

    public StringName ReloadClip { get; }

    /// <summary>The type of <paramref name="family"/>.</summary>
    public static WeaponType Of(WeaponFamily family)
    {
        foreach (var type in All)
        {
            if (type.Family == family)
            {
                return type;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(family), family, "No weapon type for this family.");
    }
}
