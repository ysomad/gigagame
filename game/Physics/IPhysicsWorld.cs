using Godot;

namespace Game.Physics;

/// <summary>
/// Read-only queries against the physics world. The simulation never steps physics: players move
/// kinematically with these queries, so ticks can be re-simulated.
/// </summary>
public interface IPhysicsWorld
{
    /// <summary>A ray starting inside geometry does not hit it.</summary>
    bool RayCast(Vector3 from, Vector3 to, uint collisionMask, out PhysicsHit hit);

    /// <summary>
    /// Sweeps <paramref name="shape"/>, centered at <paramref name="from"/>, along <paramref name="motion"/>.
    /// Geometry the shape starts inside is ignored, so a stuck shape can move out (Jolt's behavior).
    /// A start exactly touching a face and moving into it hits at fraction 0.
    /// </summary>
    bool ShapeCast(
        in ShapeDescription shape,
        Vector3 from,
        Vector3 motion,
        uint collisionMask,
        out PhysicsHit hit);

    /// <summary>True when <paramref name="shape"/> at <paramref name="position"/> overlaps geometry.</summary>
    bool Overlaps(in ShapeDescription shape, Vector3 position, uint collisionMask);
}
