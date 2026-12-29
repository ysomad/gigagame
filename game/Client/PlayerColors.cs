using Godot;

namespace Game.Client;

/// <summary>
/// The color another player's body is drawn in: picked from the entity id, so every client draws the same
/// player the same way, and spread so that ids in a row get unrelated colors.
/// </summary>
public static class PlayerColors
{
    private static readonly Color[] Palette =
    {
        new(0.85f, 0.45f, 0.05f),
        new(0.1f, 0.55f, 0.95f),
        new(0.9f, 0.15f, 0.2f),
        new(0.2f, 0.8f, 0.3f),
        new(0.95f, 0.85f, 0.1f),
        new(0.65f, 0.25f, 0.9f),
        new(0.1f, 0.85f, 0.85f),
        new(0.95f, 0.4f, 0.7f),
    };

    public static Color For(int entityId)
    {
        var spread = unchecked((uint)entityId * 2654435761u);
        return Palette[spread % (uint)Palette.Length];
    }
}
