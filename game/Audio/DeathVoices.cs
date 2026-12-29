using System;

namespace Game.Audio;

/// <summary>
/// Which scream a player dies with: picked from their server entity id, so it stays theirs for the match
/// and every client hears the same one, with nothing sent.
/// </summary>
public static class DeathVoices
{
    private static readonly SoundId[] All =
    {
        SoundId.MinecraftPillagerDeath,
        SoundId.Tf2ScoutDeath,
        SoundId.Tf2SpyDeath,
        SoundId.Tf2PyroDeath,
    };

    public static ReadOnlySpan<SoundId> Voices => All;

    public static SoundId Of(int entityId)
    {
        // Ids are handed out in order: a hash spreads neighbours over the voices instead of cycling them.
        var hash = unchecked((uint)entityId * 2654435761u);
        return All[(int)((hash >> 16) % (uint)All.Length)];
    }
}
