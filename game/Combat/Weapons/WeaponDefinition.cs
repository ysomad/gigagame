using Game.Audio;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// Everything one weapon is: its balance, how it is held and animated (its family), its look (a scene placed
/// by eye, see <see cref="Assets.Weapon"/>) and its sounds. Plain data, so the simulation reads it too.
/// </summary>
public sealed class WeaponDefinition
{
    public const int KillIconWidth = 36;
    public const int KillIconHeight = 16;

    public WeaponDefinition(
        WeaponId id,
        string name,
        WeaponFamily family,
        string scene,
        float length,
        Color standInColor,
        SoundId shotSound,
        SoundId reloadSound,
        string killIcon,
        WeaponStats stats)
    {
        Id = id;
        Name = name;
        Family = family;
        Scene = scene;
        Length = length;
        StandInColor = standInColor;
        ShotSound = shotSound;
        ReloadSound = reloadSound;
        KillIcon = killIcon;
        Stats = stats;
    }

    public WeaponId Id { get; }

    /// <summary>Shown to the player, translated.</summary>
    public string Name { get; }

    public WeaponFamily Family { get; }

    /// <summary>The model's scene: barrel at -Z, up +Y, grip at the origin, sight and muzzle markers.</summary>
    public string Scene { get; }

    /// <summary>Longest side in meters, checked against the imported model.</summary>
    public float Length { get; }

    /// <summary>The glowing box drawn while the scene is missing.</summary>
    public Color StandInColor { get; }

    public SoundId ShotSound { get; }

    public SoundId ReloadSound { get; }

    /// <summary>
    /// The kill feed's silhouette: white SVG shapes in a <see cref="KillIconWidth"/> by
    /// <see cref="KillIconHeight"/> box, side view, muzzle to the right (toward the victim's name).
    /// </summary>
    public string KillIcon { get; }

    public WeaponStats Stats { get; }
}
