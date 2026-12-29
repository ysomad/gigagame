using Game.Audio;
using Game.Combat.Weapons.Skills;

using Godot;

namespace Game.Combat.Weapons;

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
        WeaponStats stats,
        WeaponOptic optic = WeaponOptic.IronSights,
        WeaponSkill skill = WeaponSkill.None,
        SoundId? cycleSound = null)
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
        Optic = optic;
        Skill = skill;
        CycleSound = cycleSound;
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

    /// <summary>Pistols go in the secondary slot, everything else in the primary.</summary>
    public WeaponSlot Slot => Family == WeaponFamily.Pistol ? WeaponSlot.Secondary : WeaponSlot.Primary;

    public WeaponOptic Optic { get; }

    /// <summary>What the skill key does with this weapon in hand; its cooldown is in <see cref="Stats"/>.</summary>
    public WeaponSkill Skill { get; }


    /// <summary>Played as the weapon is worked between shots (a pump, a bolt), if it is.</summary>
    public SoundId? CycleSound { get; }
}
