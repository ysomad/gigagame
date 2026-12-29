using Game.Assets;
using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns;

/// <summary>Automatic, fast and short-ranged.</summary>
public static class SubmachineGun1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.SubmachineGun1,
        Texts.SubmachineGun,
        WeaponFamily.Smg,
        ModelPaths.SubmachineGun1,
        length: 0.75f,
        standInColor: new Color(0.4f, 1f, 0.3f),
        shotSound: SoundId.SubmachineGun1Shot,
        reloadSound: SoundId.SubmachineGun1Reload,
        new WeaponStats(
            magazine: 25,
            shotTime: 0.07,
            reloadTime: 1.8,
            range: 60f,
            scopeZoom: 1.3f,
            headDamage: 30,
            chestDamage: 15,
            handsDamage: 9,
            legsDamage: 12,
            automatic: true,
            spread: new WeaponSpread(
                Hip: 0.025f,
                Scoped: 0.012f,
                ScopeInTime: 0.12,
                Move: 0.008f,
                Air: 0.03f,
                CrouchScale: 0.75f),
            drawTime: 0.45));
}
