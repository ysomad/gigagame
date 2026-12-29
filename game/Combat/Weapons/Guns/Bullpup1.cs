using Game.Assets;
using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns;

/// <summary>Automatic: a compact rifle between the submachine gun and the assault rifle.</summary>
public static class Bullpup1
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.Bullpup1,
        Texts.Bullpup,
        WeaponFamily.Rifle,
        ModelPaths.Bullpup1,
        length: 0.9375f,
        standInColor: new Color(0.3f, 0.5f, 1f),
        shotSound: SoundId.Bullpup1Shot,
        reloadSound: SoundId.Bullpup1Reload,
        new WeaponStats(
            magazine: 30,
            shotTime: 0.085,
            reloadTime: 2.4,
            range: 150f,
            scopeZoom: 1.6f,
            headDamage: 35,
            chestDamage: 19,
            handsDamage: 11,
            legsDamage: 15,
            automatic: true,
            spread: new WeaponSpread(
                Hip: 0.02f,
                Scoped: 0.004f,
                ScopeInTime: 0.18,
                Move: 0.018f,
                Air: 0.05f,
                CrouchScale: 0.7f),
            drawTime: 0.55));
}
