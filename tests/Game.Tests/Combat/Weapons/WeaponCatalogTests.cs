using System;
using System.Collections.Generic;

using Game.Audio;
using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Weapons;
using Game.Combat.Weapons.Skills;
using Game.Net.Messages;

using NUnit.Framework;

namespace Game.Tests.Combat.Weapons;

/// <summary>The catalog's constants are kept in step with its entries by hand; these pin them.</summary>
public class WeaponCatalogTests
{
    [Test]
    public void EveryIdHasItsEntryInIdOrder()
    {
        var ids = Enum.GetValues<WeaponId>();

        Assert.That(WeaponCatalog.Definitions.Length, Is.EqualTo(ids.Length));
        foreach (var id in ids)
        {
            Assert.That(WeaponCatalog.Of(id).Id, Is.EqualTo(id));
        }
    }

    [Test]
    public void LastIdIsTheLargestId()
    {
        var ids = Enum.GetValues<WeaponId>();

        Assert.That(WeaponCatalog.LastId, Is.EqualTo(ids[^1]));
    }

    [Test]
    public void MaxMagazineIsTheLargestMagazine()
    {
        var largest = 0;
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            largest = Math.Max(largest, weapon.Stats.Magazine);
        }

        Assert.That(WeaponCatalog.MaxMagazine, Is.EqualTo(largest));
    }

    [Test]
    public void DamageFitsACombatEvent()
    {
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            foreach (var part in Enum.GetValues<BodyPart>())
            {
                Assert.That(weapon.Stats.Damage(part), Is.InRange(0, 255), $"{weapon.Id} {part}");
            }
        }
    }

    [Test]
    public void EverySkillHasItsEntryInIdOrderAndAWeaponSkillAnIcon()
    {
        foreach (var skill in Enum.GetValues<WeaponSkill>())
        {
            Assert.That(SkillCatalog.Of(skill).Id, Is.EqualTo(skill));
            Assert.That(SkillCatalog.Of(skill).Icon, skill == WeaponSkill.None ? Is.Empty : Is.Not.Empty);
        }
    }

    [Test]
    public void SkillCooldownsAndDrawsFitASnapshotTimer()
    {
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            Assert.That(weapon.Stats.SkillCooldownTicks, Is.LessThanOrEqualTo(SnapshotMessage.MaxTimerTicks));
            Assert.That(weapon.Stats.DrawTicks, Is.LessThanOrEqualTo(SnapshotMessage.MaxTimerTicks));
            Assert.That(weapon.Stats.ScopeInTicks, Is.LessThanOrEqualTo(PlayerCombat.MaxScopeInTicks));
            Assert.That(weapon.Stats.BloomMax * 1000f, Is.LessThanOrEqualTo(PlayerCombat.MaxBloomMilliDegrees));
        }
    }

    [Test]
    public void PistolsAreSecondaryAndEverythingElsePrimary()
    {
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            var expected = weapon.Family == WeaponFamily.Pistol ? WeaponSlot.Secondary : WeaponSlot.Primary;
            Assert.That(WeaponCatalog.SlotOf(weapon.Id), Is.EqualTo(expected), weapon.Id.ToString());
        }

        Assert.That(WeaponCatalog.SlotOf(WeaponCatalog.Loadout), Is.EqualTo(WeaponSlot.Secondary));
    }

    [Test]
    public void EveryGunSoundsItsOwn()
    {
        var shots = new HashSet<SoundId>();
        var reloads = new HashSet<SoundId>();
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            Assert.That(shots.Add(weapon.ShotSound), Is.True, $"{weapon.Id} shot");
            Assert.That(reloads.Add(weapon.ReloadSound), Is.True, $"{weapon.Id} reload");
        }
    }
}
