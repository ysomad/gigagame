using Game.Assets;
using Game.Audio;
using Game.Combat.Weapons.Skills;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns;

/// <summary>
/// Kills with one shot up close, and scoped its pellets close up and carry far; from the third shot after picking
/// it up, any shot may blow it up in the hands (<see cref="Explosions.GunExplosion"/>). Its skill does it on purpose
/// (<see cref="ExplosionSkill"/>).
/// </summary>
public static class Shotgun1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.Shotgun1,
        Texts.Shotgun,
        WeaponFamily.Shotgun,
        ModelPaths.Shotgun1,
        length: 1.25f,
        standInColor: new Color(1f, 0.2f, 0.8f),
        shotSound: SoundId.Shotgun1Shot,
        reloadSound: SoundId.Shotgun1Reload,
        new WeaponStats(
            magazine: 8,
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
                Hip: 0.015f,
                Scoped: 0.005f,
                ScopeInTime: 0.2,
                Move: 0.01f,
                Air: 0.02f,
                CrouchScale: 0.8f),
            scopedPelletSpread: 1f,
            scopedRange: 70f,
            skillCooldown: 1,
            drawTime: 0.6),
        skill: WeaponSkill.Explosion,
        cycleSound: SoundId.Shotgun1Pump);
}
