using System;

using Godot;

namespace Game.Physics;

/// <summary>
/// <see cref="IPhysicsWorld"/> over Jolt through query nodes made once: <see cref="ShapeCast3D"/> per
/// shape and one <see cref="RayCast3D"/>. Their results stay on the engine side and come back as
/// structs, so queries allocate nothing (Godot's <c>DirectSpaceState</c> queries allocate per call).
/// Every shape a query may use is given to the constructor. Queries run on the main thread.
/// </summary>
public partial class GodotPhysicsWorld : Node3D, IPhysicsWorld
{
    private readonly ShapeDescription[] _shapes;
    private readonly ShapeCast3D[] _casts;
    private readonly RayCast3D _ray = new() { Enabled = false, TopLevel = true, CollisionMask = CollisionLayers.World };

    /// <summary>Each query node's mask as last set: setting it is an engine call, so only a change sets it.</summary>
    private readonly uint[] _castMasks;
    private uint _rayMask = CollisionLayers.World;

    public GodotPhysicsWorld(params ShapeDescription[] shapes)
    {
        _shapes = shapes;
        _casts = new ShapeCast3D[shapes.Length];
        _castMasks = new uint[shapes.Length];
        for (var i = 0; i < shapes.Length; i++)
        {
            _casts[i] = new ShapeCast3D
            {
                Enabled = false,
                TopLevel = true,
                Shape = ToGodot(shapes[i]),
                MaxResults = 1,
                CollisionMask = CollisionLayers.World,
            };
            _castMasks[i] = CollisionLayers.World;
        }
    }

    public override void _Ready()
    {
        AddChild(_ray);
        for (var i = 0; i < _casts.Length; i++)
        {
            AddChild(_casts[i]);
        }
    }

    public bool RayCast(Vector3 from, Vector3 to, uint collisionMask, out PhysicsHit hit)
    {
        var motion = to - from;
        if (collisionMask != _rayMask)
        {
            _rayMask = collisionMask;
            _ray.CollisionMask = collisionMask;
        }

        _ray.Position = from;
        _ray.TargetPosition = motion;
        _ray.ForceRaycastUpdate();
        if (!_ray.IsColliding())
        {
            hit = default;
            return false;
        }

        var point = _ray.GetCollisionPoint();
        var length = motion.Length();
        var fraction = length > 0f ? from.DistanceTo(point) / length : 0f;
        var normal = _ray.GetCollisionNormal();
        hit = new PhysicsHit(point, normal, fraction, PhysicsHit.WorldEntityId);
        return true;
    }

    public bool ShapeCast(
        in ShapeDescription shape,
        Vector3 from,
        Vector3 motion,
        uint collisionMask,
        out PhysicsHit hit)
    {
        var cast = Prepare(shape, from, motion, collisionMask);

        // A shape that only touches something at the end still reports a collision, at fraction 1.
        var fraction = cast.IsColliding() ? cast.GetClosestCollisionSafeFraction() : 1f;
        if (fraction >= 1f)
        {
            hit = default;
            return false;
        }

        hit = new PhysicsHit(
            cast.GetCollisionPoint(0),
            cast.GetCollisionNormal(0),
            fraction,
            PhysicsHit.WorldEntityId);
        return true;
    }

    /// <summary>Only static map geometry is in Jolt, so every overlap is the world. Touching counts.</summary>
    public bool Overlaps(in ShapeDescription shape, Vector3 position, uint collisionMask) =>
        Prepare(shape, position, Vector3.Zero, collisionMask).IsColliding();

    private ShapeCast3D Prepare(
        in ShapeDescription shape,
        Vector3 from,
        Vector3 motion,
        uint collisionMask)
    {
        var index = IndexOf(shape);
        var cast = _casts[index];
        if (collisionMask != _castMasks[index])
        {
            _castMasks[index] = collisionMask;
            cast.CollisionMask = collisionMask;
        }

        cast.Position = from;
        cast.TargetPosition = motion;
        cast.ForceShapecastUpdate();
        return cast;
    }

    private int IndexOf(in ShapeDescription shape)
    {
        for (var i = 0; i < _shapes.Length; i++)
        {
            if (_shapes[i].Equals(shape))
            {
                return i;
            }
        }

        throw new ArgumentException("Shape was not given to the constructor.", nameof(shape));
    }

    private static BoxShape3D ToGodot(in ShapeDescription shape) => new() { Size = shape.HalfExtents * 2f };

}
