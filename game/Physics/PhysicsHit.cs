using Godot;

namespace Game.Physics;

/// <summary>Result of a ray cast or shape cast.</summary>
public readonly struct PhysicsHit
{
    /// <summary>Entity id for hits on world geometry.</summary>
    public const int WorldEntityId = -1;

    public PhysicsHit(Vector3 position, Vector3 normal, float fraction, int entityId)
    {
        Position = position;
        Normal = normal;
        Fraction = fraction;
        EntityId = entityId;
    }

    public Vector3 Position { get; }

    public Vector3 Normal { get; }

    /// <summary>Distance along the motion where the hit happened, 0 to 1.</summary>
    public float Fraction { get; }

    public int EntityId { get; }
}
