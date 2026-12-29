namespace Game.Combat.Scores;

/// <summary>
/// Who gets an assist: each player other than the killer who hurt the victim during the victim's current life.
/// The players who hurt a victim are a bit mask of their slot indexes, cleared when the victim spawns.
/// </summary>
public static class Scoring
{
    public static int WithDamageFrom(int damagedBy, int attackerSlot) => damagedBy | (1 << attackerSlot);

    /// <summary>A slot that leaves or is taken by a newcomer is forgotten by every victim.</summary>
    public static int Without(int damagedBy, int slot) => damagedBy & ~(1 << slot);

    public static bool IsAssist(int damagedBy, int slot, int killerSlot) =>
        slot != killerSlot && (damagedBy & (1 << slot)) != 0;
}
