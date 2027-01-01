using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns.SniperRifle1;

/// <summary>One shot to the chest kills; deep zoom, slow bolt, a thick round that is easier to land.</summary>
public static class SniperRifle1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.SniperRifle1,
        Texts.SniperRifle,
        WeaponFamily.Sniper,
        length: 1.784f,
        standInColor: new Color(0.7f, 0.3f, 1f),
        shotSound: SoundId.SniperRifle1Shot,
        reloadSound: SoundId.SniperRifle1Reload,
        new WeaponStats(
            magazine: 10,
            shotTime: 1.4,
            reloadTime: 3,
            range: 500f,
            scopeZoom: 4f,
            headDamage: 200,
            chestDamage: 100,
            handsDamage: 40,
            legsDamage: 60,
            spread: new WeaponSpread(
                Hip: 1.5f,
                Scoped: 0f,
                ScopeInTime: 0.25,
                Move: 0.06f,
                Air: 0.1f,
                CrouchScale: 0.7f),
            drawTime: 0.9,
            bulletRadius: 0.1f),
        optic: WeaponOptic.Scope,
        cycleSound: SoundId.SniperRifle1Bolt,
        shotVolumeDb: 6f);
}
