using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Simulation.Poses;

using System;
using System.Reflection;

namespace Game.Simulation;

/// <summary>
/// The tuning a process plays with: loaded once at start, before any tick. Server and client must agree,
/// so the client sends <see cref="Hash"/> on connect and the server refuses a different one.
/// </summary>
public static class Tuning
{
    /// <summary>Settings classes whose tunable properties go into <see cref="Hash"/>.</summary>
    private static readonly Type[] SettingsTypes = { typeof(MovementSettings), typeof(WeaponSettings) };

    /// <summary>Applies the edited tuning resources; the composition root loads them.</summary>
    public static void Load(MovementTuning movement, WeaponTuning weapons)
    {
        MovementSettings.Apply(movement);
        WeaponSettings.Apply(weapons);
        WeaponCatalog.Apply(weapons);
    }

    /// <summary>
    /// FNV-1a over every tunable value, in name order, then every weapon's in catalog order. Not the hitbox poses
    /// (<see cref="PoseBank"/>): baked by the engine at start, their last bits differ between platforms (a Windows
    /// client, a macOS server) though the build is the same; they ship with it, and the server judges hits.
    /// Allocates: call once per connection.
    /// </summary>
    public static uint Hash()
    {
        var hash = Fnv.Offset;
        foreach (var type in SettingsTypes)
        {
            foreach (var property in TunableProperties(type))
            {
                hash = Mix(hash, property.Name, property.GetValue(null));
            }
        }

        var stats = TunableProperties(typeof(WeaponStats));
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            foreach (var property in stats)
            {
                hash = Mix(hash, property.Name, property.GetValue(weapon.Stats));
            }
        }

        return hash;
    }

    /// <summary>
    /// Public properties with a setter, static or not: the ones a tuning resource overrides. Settings classes
    /// have them static, <see cref="WeaponStats"/> per weapon.
    /// </summary>
    public static PropertyInfo[] TunableProperties(Type settings)
    {
        var flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
        var all = settings.GetProperties(flags);
        var tunable = Array.FindAll(all, property => property.SetMethod != null);
        Array.Sort(tunable, (a, b) => string.CompareOrdinal(a.Name, b.Name));
        return tunable;
    }

    private static uint Mix(uint hash, string name, object? value)
    {
        var bits = value switch
        {
            float number => BitConverter.SingleToUInt32Bits(number),
            int number => (uint)number,
            var other => throw new NotSupportedException($"{name} is {other?.GetType()}."),
        };
        return Fnv.Mix(hash, bits);
    }
}
