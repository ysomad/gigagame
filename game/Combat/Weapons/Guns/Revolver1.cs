using Game.Assets;
using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns;

/// <summary>Heavy rounds, slow to fire and slower to reload: two to the body kill.</summary>
public static class Revolver1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.Revolver1,
        Texts.Revolver,
        WeaponFamily.Pistol,
        ModelPaths.Revolver1,
        length: 0.486f,
        standInColor: new Color(1f, 0.8f, 0.2f),
        shotSound: SoundId.Revolver1Shot,
        reloadSound: SoundId.Revolver1Reload,
        new WeaponStats(
            magazine: 4,
            shotTime: 0.5,
            reloadTime: 2.2,
            range: 200f,
            scopeZoom: 1.5f,
            headDamage: 90,
            chestDamage: 50,
            handsDamage: 25,
            legsDamage: 50,
            spread: new WeaponSpread(
                Hip: 0.02f,
                Scoped: 0f,
                ScopeInTime: 0.15,
                Move: 0.015f,
                Air: 0.04f,
                CrouchScale: 0.7f),
            drawTime: 0.4));
}
