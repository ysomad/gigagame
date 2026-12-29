using System;

namespace Game.Simulation.Packing;

/// <summary>
/// Pitch in the same 16-bit turn steps as <see cref="YawAngle"/>, limited to straight up and to
/// <see cref="MaxDown"/> below the horizon.
/// </summary>
public static class PitchAngle
{
    /// <summary>A quarter turn: 90 degrees, positive looks up.</summary>
    public const short Max = 1 << 14;

    /// <summary>
    /// 70 degrees down: further, the own body seen from inside shows where its upper half was cut off.
    /// </summary>
    public const short MaxDown = Max * 7 / 9;

    private const float StepsPerTurn = ushort.MaxValue + 1f;

    public static short Clamp(int pitch) => (short)Math.Clamp(pitch, -MaxDown, Max);

    public static float ToRadians(short pitch) => pitch * (MathF.Tau / StepsPerTurn);

    public static short FromRadians(float radians) => Clamp((int)MathF.Round(radians / MathF.Tau * StepsPerTurn));
}
