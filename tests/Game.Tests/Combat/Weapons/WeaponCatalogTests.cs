using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Weapons;

using System;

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
}
