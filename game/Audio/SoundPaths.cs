namespace Game.Audio;

/// <summary>
/// The only place that knows sound files. Each is an <c>AudioStreamRandomizer</c> resource in
/// <c>res://Audio/Sounds/</c> (variations, random pitch and volume) over recorded sounds in
/// <c>res://Audio/Recorded/</c> (sources and licences in its License.txt).
/// A missing file plays nothing, so the game runs before the packs are imported.
/// </summary>
public static class SoundPaths
{
    private const string Folder = "res://Audio/Sounds/";
    public const string SfxBus = "SFX";
    public const string UiBus = "UI";

    public static string Of(SoundId id) => id switch
    {
        SoundId.Pistol1Shot => Folder + "pistol1_shot.tres",
        SoundId.Pistol1Reload => Folder + "pistol1_reload.tres",
        SoundId.HitMarker => Folder + "hit_marker.tres",
        SoundId.MinecraftPillagerDeath => Folder + "minecraft_pillager_death.tres",
        SoundId.Tf2ScoutDeath => Folder + "tf2_scout_death.tres",
        SoundId.Tf2SpyDeath => Folder + "tf2_spy_death.tres",
        SoundId.Tf2PyroDeath => Folder + "tf2_pyro_death.tres",
        SoundId.MinecraftZombieDeath => Folder + "minecraft_zombie_death.tres",
        SoundId.GenericDeath => Folder + "generic_death.tres",
        SoundId.WowHumanDeath => Folder + "wow_human_death.tres",
        SoundId.Hl2MetrocopDeath => Folder + "hl2_metrocop_death.tres",
        SoundId.StarWarsDeath => Folder + "star_wars_death.tres",
        SoundId.Re4LeonDeath => Folder + "re4_leon_death.tres",
        SoundId.StalkerBanditDeath => Folder + "stalker_bandit_death.tres",
        SoundId.Footstep => Folder + "footstep.tres",
        SoundId.Jump => Folder + "jump.tres",
        SoundId.Slide => Folder + "slide.tres",
        SoundId.GunExplosion => Folder + "gun_explosion.tres",
        SoundId.Revolver1Shot => Folder + "revolver1_shot.tres",
        SoundId.Revolver1Reload => Folder + "revolver1_reload.tres",
        SoundId.AssaultRifle1Shot => Folder + "assaultrifle1_shot.tres",
        SoundId.AssaultRifle1Reload => Folder + "assaultrifle1_reload.tres",
        SoundId.AssaultRifle2Shot => Folder + "assaultrifle2_shot.tres",
        SoundId.AssaultRifle2Reload => Folder + "assaultrifle2_reload.tres",
        SoundId.Bullpup1Shot => Folder + "bullpup1_shot.tres",
        SoundId.Bullpup1Reload => Folder + "bullpup1_reload.tres",
        SoundId.Shotgun1Shot => Folder + "shotgun1_shot.tres",
        SoundId.Shotgun1Reload => Folder + "shotgun1_reload.tres",
        SoundId.Shotgun1Pump => Folder + "shotgun1_pump.tres",
        SoundId.SniperRifle1Shot => Folder + "sniperrifle1_shot.tres",
        SoundId.SniperRifle1Reload => Folder + "sniperrifle1_reload.tres",
        SoundId.SniperRifle1Bolt => Folder + "sniperrifle1_bolt.tres",
        SoundId.RocketLauncher1Shot => Folder + "rocketlauncher1_shot.tres",
        SoundId.RocketLauncher1Reload => Folder + "rocketlauncher1_reload.tres",
        SoundId.WeaponPickup => Folder + "weapon_pickup.tres",
        SoundId.WeaponDraw => Folder + "weapon_draw.tres",
        SoundId.StrikeSwing => Folder + "strike_swing.tres",
        SoundId.StrikeHit => Folder + "strike_hit.tres",
        _ => Folder + "land.tres",
    };

    public static string BusOf(SoundId id) => id == SoundId.HitMarker ? UiBus : SfxBus;
}
