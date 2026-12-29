using Game.Assets;
using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns;

/// <summary>Automatic all-rounder.</summary>
public static class AssaultRifle1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.AssaultRifle1,
        Texts.AssaultRifle,
        WeaponFamily.Rifle,
        ModelPaths.AssaultRifle1,
        length: 0.88f,
        standInColor: new Color(1f, 0.4f, 0.2f),
        shotSound: SoundId.AssaultRifle1Shot,
        reloadSound: SoundId.AssaultRifle1Reload,
        new WeaponStats(
            magazine: 30,
            shotTime: 0.085,
            reloadTime: 2.2,
            range: 200f,
            scopeZoom: 1.6f,
            headDamage: 40,
            chestDamage: 22,
            handsDamage: 12,
            legsDamage: 17,
            automatic: true,
            spread: new WeaponSpread(
                Hip: 0.02f,
                Scoped: 0.003f,
                ScopeInTime: 0.2,
                Move: 0.02f,
                Air: 0.05f,
                CrouchScale: 0.7f),
            drawTime: 0.6));
}
