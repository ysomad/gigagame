using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation;

using System;
using System.Reflection;

using NUnit.Framework;

namespace Game.Tests.Simulation;

/// <summary>Tuning resources and settings are kept in step by hand; these pin them. No engine needed.</summary>
public class TuningTests
{
    private static readonly (Type Settings, Type Resource)[] Pairs =
    {
        (typeof(MovementSettings), typeof(MovementTuning)),
        (typeof(WeaponSettings), typeof(WeaponTuning)),
        (typeof(WeaponStats), typeof(WeaponStatsTuning)),
    };

    /// <summary>Resource properties that say what is tuned rather than tune a number.</summary>
    private static readonly string[] NotSettings = { nameof(WeaponTuning.Weapons), nameof(WeaponStatsTuning.Weapon) };

    [Test]
    public void EveryTunableSettingHasAnExportedResourceProperty()
    {
        foreach (var (settings, resource) in Pairs)
        {
            foreach (var property in Tuning.TunableProperties(settings))
            {
                Assert.That(
                    FindResourceProperty(resource, property.Name),
                    Is.Not.Null,
                    $"{resource.Name} lacks an export for {settings.Name}.{property.Name}.");
            }
        }
    }

    [Test]
    public void EveryResourcePropertyIsATunableSetting()
    {
        foreach (var (settings, resource) in Pairs)
        {
            var flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            var declared = resource.GetProperties(flags);
            var tunable = Tuning.TunableProperties(settings);
            foreach (var property in declared)
            {
                if (Array.IndexOf(NotSettings, property.Name) >= 0)
                {
                    continue;
                }

                var match = Array.Find(tunable, setting => FindResourceProperty(resource, setting.Name) == property);
                Assert.That(match, Is.Not.Null, $"{resource.Name}.{property.Name} sets nothing in {settings.Name}.");
            }
        }
    }

    /// <summary>A setting in ticks is exported in seconds: X, XTime or X for XTicks; XCosine is the arc X.</summary>
    private static PropertyInfo? FindResourceProperty(Type resource, string settingName)
    {
        var baseName = settingName;
        foreach (var suffix in new[] { "Ticks", "Cosine" })
        {
            if (baseName.EndsWith(suffix, StringComparison.Ordinal))
            {
                baseName = baseName[..^suffix.Length];
            }
        }

        return resource.GetProperty(settingName) ?? resource.GetProperty(baseName)
            ?? resource.GetProperty(baseName + "Time");
    }
}
