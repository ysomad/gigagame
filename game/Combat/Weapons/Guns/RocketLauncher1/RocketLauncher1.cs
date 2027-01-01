using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns.RocketLauncher1;

/// <summary>
/// Fires slow rockets that explode where they land (<see cref="Projectiles.ProjectileFlight"/>): a direct hit and the
/// splash around it hurt, and the blast throws bodies, its shooter's too, so a rocket at the feet is a jump. Numbers
/// after Quake 3's: 900 units a second, 100 direct and 100 splash over 120 units, half the splash to oneself.
/// Placeholder model of plain shapes and the shotgun's recordings pitched down until real ones are imported.
/// </summary>
public static class RocketLauncher1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.RocketLauncher1,
        Texts.RocketLauncher,
        WeaponFamily.Shotgun,
        length: 1.15f,
        standInColor: new Color(1f, 0.45f, 0.1f),
        shotSound: SoundId.RocketLauncher1Shot,
        reloadSound: SoundId.RocketLauncher1Reload,
        new WeaponStats(
            magazine: 4,
            shotTime: 0.8,
            reloadTime: 2.2,
            range: 0f,
            scopeZoom: 1.2f,
            headDamage: 0,
            chestDamage: 0,
            handsDamage: 0,
            legsDamage: 0,
            drawTime: 0.6,
            projectile: new ProjectileStats(
                Speed: 28f,
                Radius: 0.1f,
                Lifetime: 5,
                DirectDamage: 100,
                SplashDamage: 100,
                SplashRadius: 3.75f,
                SelfDamageScale: 0.5f,
                Knockback: 16f,
                SelfKnockbackScale: 1f)),
        optic: WeaponOptic.None);
}
