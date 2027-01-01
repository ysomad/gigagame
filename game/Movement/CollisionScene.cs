using System;

using Game.Physics;

using Godot;

namespace Game.Movement;

/// <summary>
/// What a moving player collides with: the map, through the physics world, and other players' hulls,
/// in plain box math. Hulls with the mover's own entity id are skipped.
/// </summary>
public readonly ref struct CollisionScene
{
    private readonly ReadOnlySpan<PlayerHull> _players;
    private readonly int _selfEntityId;

    public CollisionScene(IPhysicsWorld world, ReadOnlySpan<PlayerHull> players, int selfEntityId)
    {
        World = world;
        _players = players;
        _selfEntityId = selfEntityId;
    }

    public IPhysicsWorld World { get; }

    /// <summary>Sweeps a box hull centered at <paramref name="center"/>; the nearer of map and player hits.</summary>
    public bool Cast(in ShapeDescription hull, Vector3 center, Vector3 motion, out PhysicsHit hit)
    {
        var found = World.ShapeCast(hull, center, motion, CollisionLayers.World, out hit);
        var half = hull.HalfExtents;
        for (var i = 0; i < _players.Length; i++)
        {
            var other = _players[i];
            if (other.EntityId == _selfEntityId
                || !BoxMath.TrySweep(other.Min - half, other.Max + half, center, motion, out var fraction, out var n)
                || (found && fraction >= hit.Fraction))
            {
                continue;
            }

            hit = new PhysicsHit(center + motion * fraction, n, fraction, other.EntityId);
            found = true;
        }

        return found;
    }

    /// <summary>Whether the hull overlaps the map or another player.</summary>
    public bool Overlaps(in ShapeDescription hull, Vector3 center)
    {
        if (OverlapsMap(hull, center))
        {
            return true;
        }

        var half = hull.HalfExtents;
        for (var i = 0; i < _players.Length; i++)
        {
            var other = _players[i];
            if (other.EntityId != _selfEntityId && BoxMath.Overlaps(other.Min, other.Max, center - half, center + half))
            {
                return true;
            }
        }

        return false;
    }

    public bool OverlapsMap(in ShapeDescription hull, Vector3 center)
    {
        return World.Overlaps(hull, center, CollisionLayers.World);
    }
}
