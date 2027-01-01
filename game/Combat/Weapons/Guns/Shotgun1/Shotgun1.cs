using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns.Shotgun1;

/// <summary>
/// Kills with one shot up close, and scoped its pellets close up and carry far; from the third shot after picking
/// it up, any shot may blow it up in the hands (<see cref="Explosions.GunExplosion"/>).
/// </summary>
public static class Shotgun1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.Shotgun1,
        Texts.Shotgun,
        WeaponFamily.Shotgun,
        length: 1.25f,
        standInColor: new Color(1f, 0.2f, 0.8f),
        shotSound: SoundId.Shotgun1Shot,
        reloadSound: SoundId.Shotgun1Reload,
        new WeaponStats(
            magazine: 6,
            shotTime: 0.6,
            reloadTime: 2.8,
            range: 30f,
            scopeZoom: 1.2f,
            headDamage: 70,
            chestDamage: 35,
            handsDamage: 20,
            legsDamage: 25,
            pellets: 10,
            pelletSpread: 4f,
            mishapChance: 0.3f,
            mishapSafeShots: 2,
            fragmentCount: 32,
            fragmentRange: 6f,
            fragmentDamage: 45,
            blastRadius: 3f,
            spread: new WeaponSpread(
                Hip: 0.5f,
                Scoped: 0.005f,
                ScopeInTime: 0.2,
                Move: 0.01f,
                Air: 0.02f,
                CrouchScale: 0.8f),
            scopedPelletSpread: 1f,
            scopedRange: 70f,
            drawTime: 0.6),
        cycleSound: SoundId.Shotgun1Pump);
}
