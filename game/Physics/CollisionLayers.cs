namespace Game.Physics;

/// <summary>Collision layer bits, shared with the Godot map scenes (layer 1 = bit 0).</summary>
public static class CollisionLayers
{
    /// <summary>Static map geometry: the only thing in the physics engine.</summary>
    public const uint World = 1;
}
