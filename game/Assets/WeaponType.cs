using Game.Combat;
using Game.Combat.Weapons;

using System;

using Godot;

namespace Game.Assets;

/// <summary>
/// A family of weapons held and animated alike: every pistol uses the pistol's hold in the hand (its scene,
/// see <see cref="WeaponHold"/>), the character's pistol clips and the pistol's first-person poses (its
/// marker group in the viewmodel scene). A <see cref="Weapon"/> adds only its own model; which family a
/// weapon is comes from <see cref="WeaponCatalog"/>.
/// </summary>
public sealed class WeaponType
{
    public static readonly WeaponType Pistol = new(
        WeaponFamily.Pistol,
        "Pistol",
        ModelPaths.PistolHold,
        ModelPaths.PistolIdleClip,
        ModelPaths.PistolAimClip,
        ModelPaths.PistolReloadClip);

    private static readonly WeaponType[] All = { Pistol };

    private WeaponType(
        WeaponFamily family,
        string name,
        string holdScene,
        string idleClip,
        string aimClip,
        string reloadClip)
    {
        Family = family;
        Name = name;
        HoldScene = holdScene;
        IdleClip = idleClip;
        AimClip = aimClip;
        ReloadClip = reloadClip;
    }

    public WeaponFamily Family { get; }

    /// <summary>Its name, and the name of its marker group in the viewmodel scene.</summary>
    public string Name { get; }

    /// <summary>The scene that places this type in the character's hand, edited by eye.</summary>
    public string HoldScene { get; }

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

    /// <summary>The type called <paramref name="name"/>, or null.</summary>
    public static WeaponType? Find(string name)
    {
        foreach (var type in All)
        {
            if (type.Name == name)
            {
                return type;
            }
        }

        return null;
    }
}
