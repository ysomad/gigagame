using Game.Simulation;

using Godot;

namespace Game.Movement;

/// <summary>A player's collision box: axis-aligned, standing on <see cref="Feet"/>.</summary>
public readonly struct PlayerHull
{
    public PlayerHull(int entityId, Vector3 feet, Stance stance)
    {
        EntityId = entityId;
        Feet = feet;
        Height = MovementSettings.HullHeightOf(stance);
    }

    public int EntityId { get; }

    public Vector3 Feet { get; }

    public float Height { get; }

    public Vector3 Min => Feet - new Vector3(MovementSettings.HullHalfWidth, 0f, MovementSettings.HullHalfWidth);

    public Vector3 Max => Feet + new Vector3(MovementSettings.HullHalfWidth, Height, MovementSettings.HullHalfWidth);

    public static PlayerHull Of(in PlayerState player) =>
        new(player.EntityId, player.Position, player.Stance);
}
