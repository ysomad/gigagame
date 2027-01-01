using System;

using Game.Simulation;

namespace Game.Audio;

/// <summary>
/// Which scream a player dies with. The server picks one at join, unused by anyone playing while any is left,
/// and sends its index with the player's name, so every client hears the same one.
/// </summary>
public static class DeathVoices
{
    /// <summary>Most voices there can be: the wire width of an index and the bits of a taken mask.</summary>
    public const int MaxVoices = FreeIndex.MaxCount;

    private static readonly SoundId[] All =
    [
        SoundId.MinecraftPillagerDeath,
        SoundId.Tf2ScoutDeath,
        SoundId.Tf2SpyDeath,
        SoundId.Tf2PyroDeath,
        SoundId.MinecraftZombieDeath,
        SoundId.GenericDeath,
        SoundId.WowHumanDeath,
        SoundId.Hl2MetrocopDeath,
        SoundId.StarWarsDeath,
        SoundId.Re4LeonDeath,
        SoundId.StalkerBanditDeath,
    ];

    public static ReadOnlySpan<SoundId> Voices => All;

    public static int Count => All.Length;

    public static SoundId At(int index) => All[index];
}
