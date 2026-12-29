using System;

using Godot;

namespace Game.Simulation.Packing;

/// <summary>Yaw as a 16-bit turn fraction, so client and server share the exact same angle.</summary>
public static class YawAngle
{
    private const float StepsPerTurn = ushort.MaxValue + 1f;

    public static float ToRadians(ushort yaw) => yaw * (MathF.Tau / StepsPerTurn);

    public static ushort FromRadians(float radians)
    {
        var turns = radians / MathF.Tau;
        turns -= MathF.Floor(turns);
        return (ushort)((int)MathF.Round(turns * StepsPerTurn) & ushort.MaxValue);
    }

    /// <summary>The yaw facing <paramref name="direction"/>'s horizontal part; yaw 0 faces -Z.</summary>
    public static ushort Toward(Vector3 direction) => FromRadians(MathF.Atan2(-direction.X, -direction.Z));

    /// <summary>Radians from <paramref name="from"/> to <paramref name="to"/> along the shorter arc.</summary>
    public static float Difference(ushort from, ushort to) => (short)(to - from) * (MathF.Tau / StepsPerTurn);

    /// <summary>Within <paramref name="limitDegrees"/> of <paramref name="center"/>, the nearer edge if not.</summary>
    public static ushort ClampAround(ushort yaw, ushort center, float limitDegrees)
    {
        var limit = (int)MathF.Round(limitDegrees / 360f * StepsPerTurn);
        var delta = Math.Clamp((int)(short)(yaw - center), -limit, limit);
        return (ushort)(center + delta);
    }

    /// <summary>Interpolates along the shorter arc.</summary>
    public static ushort Lerp(ushort from, ushort to, float fraction)
    {
        var delta = (short)(to - from);
        return (ushort)(from + (int)MathF.Round(delta * fraction));
    }
}
