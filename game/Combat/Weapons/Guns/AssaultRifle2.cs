using Game.Assets;
using Game.Audio;
using Game.UI;

using Godot;

namespace Game.Combat.Weapons.Guns;

/// <summary>Automatic battle rifle: slower and harder-hitting than the assault rifle.</summary>
public static class AssaultRifle2
{
    public static readonly WeaponDefinition Definition = new(
        WeaponId.AssaultRifle2,
        Texts.BattleRifle,
        WeaponFamily.Rifle,
        ModelPaths.AssaultRifle2,
        length: 1.1f,
        standInColor: new Color(0.9f, 0.2f, 0.2f),
        shotSound: SoundId.AssaultRifle2Shot,
        reloadSound: SoundId.AssaultRifle2Reload,
        new WeaponStats(
            magazine: 25,
            shotTime: 0.15,
            reloadTime: 2.5,
            range: 250f,
            scopeZoom: 1.8f,
            headDamage: 60,
            chestDamage: 32,
            handsDamage: 18,
            legsDamage: 24,
            automatic: true,
            spread: new WeaponSpread(
                Hip: 0.025f,
                Scoped: 0.0025f,
                ScopeInTime: 0.22,
                Move: 0.025f,
                Air: 0.06f,
                CrouchScale: 0.7f),
            drawTime: 0.65));
}
