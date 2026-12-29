using System;

namespace Game.Simulation.Packing;

/// <summary>
/// Symmetric fixed-point quantization: a float in [-limit, limit] becomes an integer step in
/// [-MaxStep, MaxStep]. Zero is exact, and snapping twice gives the same value.
/// </summary>
public static class Quantization
{
    public static int MaxStep(int bitCount) => (1 << (bitCount - 1)) - 1;

    public static int ToSteps(float value, float limit, int bitCount)
    {
        if (!float.IsFinite(value))
        {
            return 0;
        }

        var maxStep = MaxStep(bitCount);
        var steps = Math.Round(value / (double)limit * maxStep);
        return (int)Math.Clamp(steps, -maxStep, maxStep);
    }

    public static float FromSteps(int steps, float limit, int bitCount)
    {
        return (float)(steps * (double)limit / MaxStep(bitCount));
    }

    public static float Snap(float value, float limit, int bitCount)
    {
        return FromSteps(ToSteps(value, limit, bitCount), limit, bitCount);
    }

    /// <summary>Snaps to the step on the side of <paramref name="toward"/> instead of the nearest one.</summary>
    public static float SnapToward(float value, float toward, float limit, int bitCount)
    {
        if (!float.IsFinite(value))
        {
            return 0f;
        }

        var maxStep = MaxStep(bitCount);
        var exact = value / (double)limit * maxStep;
        var steps = toward < value ? Math.Floor(exact) : Math.Ceiling(exact);
        return FromSteps((int)Math.Clamp(steps, -maxStep, maxStep), limit, bitCount);
    }
}
