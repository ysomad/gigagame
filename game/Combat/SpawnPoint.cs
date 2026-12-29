using Godot;

namespace Game.Combat;

/// <summary>A place a player can appear: feet position and facing.</summary>
public readonly struct SpawnPoint
{
    public SpawnPoint(Vector3 feet, ushort yaw)
    {
        Feet = feet;
        Yaw = yaw;
    }

    public Vector3 Feet { get; }

    public ushort Yaw { get; }
}
