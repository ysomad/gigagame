using Godot;

namespace Game.Simulation.Packing;

/// <summary>
/// Precision of networked state. The simulation snaps to it every tick, so a snapshot carries the
/// server state exactly and the client replays from the same numbers.
/// </summary>
public static class StateQuantization
{
    public const float PositionLimit = 1024f;
    public const int PositionBits = 22;
    public const float VelocityLimit = 64f;
    public const int VelocityBits = 16;

    public static void Snap(ref PlayerState state)
    {
        state.Position = SnapVector(state.Position, PositionLimit, PositionBits);
        state.Velocity = SnapVector(state.Velocity, VelocityLimit, VelocityBits);
    }

    /// <summary>A point in the world at the precision positions go on the wire.</summary>
    public static Vector3 SnapPosition(Vector3 position) => SnapVector(position, PositionLimit, PositionBits);

    /// <summary>Position snapped on the side of <paramref name="toward"/> on every axis.</summary>
    public static Vector3 SnapPositionToward(Vector3 position, Vector3 toward)
    {
        return new Vector3(
            Quantization.SnapToward(position.X, toward.X, PositionLimit, PositionBits),
            Quantization.SnapToward(position.Y, toward.Y, PositionLimit, PositionBits),
            Quantization.SnapToward(position.Z, toward.Z, PositionLimit, PositionBits));
    }

    private static Vector3 SnapVector(Vector3 value, float limit, int bitCount)
    {
        return new Vector3(
            Quantization.Snap(value.X, limit, bitCount),
            Quantization.Snap(value.Y, limit, bitCount),
            Quantization.Snap(value.Z, limit, bitCount));
    }
}
