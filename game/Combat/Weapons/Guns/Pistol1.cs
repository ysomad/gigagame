using Game.Assets;
using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns;

/// <summary>The pistol every player spawns with: semi-automatic, quick, light.</summary>
public static class Pistol1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.Pistol1,
        Texts.Pistol,
        WeaponFamily.Pistol,
        ModelPaths.Pistol1,
        length: 0.375f,
        standInColor: new Color(0.1f, 1f, 0.9f),
        shotSound: SoundId.Pistol1Shot,
        reloadSound: SoundId.Pistol1Reload,
        new WeaponStats(
            magazine: 12,
            shotTime: 0.15,
            reloadTime: 1.4,
            range: 200f,
            scopeZoom: 1.4f,
            headDamage: 50,
            chestDamage: 25,
            handsDamage: 15,
            legsDamage: 20,
            spread: new WeaponSpread(
                Hip: 0.015f,
                Scoped: 0f,
                ScopeInTime: 0.12,
                Move: 0.01f,
                Air: 0.03f,
                CrouchScale: 0.7f),
            drawTime: 0.35));
}
