namespace Game.Audio;

/// <summary>
/// The only place that knows sound files. Each is an <c>AudioStreamRandomizer</c> resource in
/// <c>res://Audio/Sounds/</c> (variations, random pitch and volume) over recorded CC0 sounds in
/// <c>res://Audio/Recorded/</c> (sources in its License.txt) or synthesized ones in <c>res://Audio/Synth/</c>.
/// A missing file plays nothing, so the game runs before the packs are imported.
/// </summary>
public static class SoundPaths
{
    private const string Folder = "res://Audio/Sounds/";
    public const string SfxBus = "SFX";
    public const string UiBus = "UI";

    public static string Of(SoundId id) => id switch
    {
        SoundId.PistolShot => Folder + "pistol_shot.tres",
        SoundId.Reload => Folder + "reload.tres",
        SoundId.HitMarker => Folder + "hit_marker.tres",
        SoundId.HeadshotMarker => Folder + "headshot_marker.tres",
        SoundId.Hurt => Folder + "hurt.tres",
        SoundId.Death => Folder + "death.tres",
        SoundId.Spawn => Folder + "spawn.tres",
        SoundId.Footstep => Folder + "footstep.tres",
        SoundId.Jump => Folder + "jump.tres",
        _ => Folder + "land.tres",
    };

    public static string BusOf(SoundId id) => id is SoundId.HitMarker or SoundId.HeadshotMarker
        ? UiBus
        : SfxBus;
}
