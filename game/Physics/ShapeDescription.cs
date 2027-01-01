using System;

using Godot;

namespace Game.Physics;

/// <summary>A collision box by value, so queries allocate nothing. Players and casts only use boxes.</summary>
public readonly struct ShapeDescription : IEquatable<ShapeDescription>
{
    private ShapeDescription(Vector3 halfExtents)
    {
        HalfExtents = halfExtents;
    }

    public Vector3 HalfExtents { get; }

    public static ShapeDescription Box(Vector3 halfExtents) => new(halfExtents);

    public bool Equals(ShapeDescription other) => HalfExtents == other.HalfExtents;

    public static bool operator ==(ShapeDescription left, ShapeDescription right) => left.Equals(right);

    public static bool operator !=(ShapeDescription left, ShapeDescription right) => !left.Equals(right);

    public override bool Equals(object? obj) => obj is ShapeDescription other && Equals(other);

    public override int GetHashCode() => HalfExtents.GetHashCode();
}
