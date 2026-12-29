using Game.Audio;

using Godot;

namespace Game.Combat;

/// <summary>
/// Everything one weapon is: its balance, how it is held and animated (its family), its look (a scene placed
/// by eye, see <see cref="Assets.Weapon"/>) and its sounds. Plain data, so the simulation reads it too.
/// </summary>
public sealed class WeaponDefinition
{
    public WeaponDefinition(
        WeaponId id,
        string name,
        WeaponFamily family,
        string scene,
        float length,
        Color standInColor,
        SoundId shotSound,
        SoundId reloadSound,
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

    public WeaponStats Stats { get; }
}
