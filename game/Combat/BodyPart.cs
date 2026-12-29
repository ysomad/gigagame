namespace Game.Combat;

/// <summary>Where an attack hit a player; each weapon does its own damage to each part.</summary>
public enum BodyPart : byte
{
    Chest,
    Head,
    Hands,
    Legs,
}
