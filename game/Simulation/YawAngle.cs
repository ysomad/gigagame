using System;

namespace Game.Simulation;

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

    /// <summary>Interpolates along the shorter arc.</summary>
    public static ushort Lerp(ushort from, ushort to, float fraction)
    {
        var delta = (short)(to - from);
        return (ushort)(from + (int)MathF.Round(delta * fraction));
    }
}
