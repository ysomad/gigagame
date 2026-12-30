using Game.Audio;
using Game.Combat.Weapons.Skills;

using Godot;

namespace Game.Combat.Weapons;

/// <summary>
/// Everything one weapon is: its balance, how it is held and animated (its family), its look (a scene placed
/// by eye in its gun's folder, see <see cref="Weapon"/>) and its sounds. Plain data, so the simulation reads it too.
/// </summary>
public sealed class WeaponDefinition
{
    public WeaponDefinition(
        WeaponId id,
        string name,
        WeaponFamily family,
        float length,
        Color standInColor,
        SoundId shotSound,
        SoundId reloadSound,
        WeaponStats stats,
        WeaponOptic optic = WeaponOptic.IronSights,
        WeaponSkill skill = WeaponSkill.None,
        SoundId? cycleSound = null,
        float shotVolumeDb = 0f)
    {
        Id = id;
        Name = name;
        Family = family;
        Length = length;
        StandInColor = standInColor;
        ShotSound = shotSound;
        ReloadSound = reloadSound;
        Stats = stats;
        Optic = optic;
        Skill = skill;
        CycleSound = cycleSound;
        ShotVolumeDb = shotVolumeDb;
    }

    public WeaponId Id { get; }

    /// <summary>Shown to the player, translated.</summary>
    public string Name { get; }

    public WeaponFamily Family { get; }

    /// <summary>Longest side in meters, checked against the imported model.</summary>
    public float Length { get; }

    /// <summary>The glowing box drawn while the scene is missing.</summary>
    public Color StandInColor { get; }

    public SoundId ShotSound { get; }

    /// <summary>Decibels the shot plays above its recording, near and far; 6 is twice as loud.</summary>
    public float ShotVolumeDb { get; }

    public SoundId ReloadSound { get; }

    public WeaponStats Stats { get; }

    /// <summary>Pistols go in the secondary slot, everything else in the primary.</summary>
    public WeaponSlot Slot => Family == WeaponFamily.Pistol ? WeaponSlot.Secondary : WeaponSlot.Primary;

    public WeaponOptic Optic { get; }

    /// <summary>What the skill key does with this weapon in hand; its cooldown is in <see cref="Stats"/>.</summary>
    public WeaponSkill Skill { get; }


    /// <summary>Played as the weapon is worked between shots (a pump, a bolt), if it is.</summary>
    public SoundId? CycleSound { get; }
}
