using System;

namespace Game.Net.Protocol;

/// <summary>
/// How long a peer held the message it answers, from that message's arrival until the answer was sent.
/// The other end takes it out of the round trip, so ping is the network alone (as Source engines do).
/// </summary>
public static class HoldTime
{
    public const int Bits = 10;

    public const double UnitSeconds = 0.00025;

    /// <summary>The top value means unknown: nothing to answer yet, or held longer than fits.</summary>
    private const uint Unknown = (1u << Bits) - 1;

    public const double MaxSeconds = (Unknown - 1) * UnitSeconds;

    /// <summary><paramref name="seconds"/> is NaN when nothing was received yet.</summary>
    public static void Write(ref BitWriter writer, double seconds)
    {
        var units = double.IsNaN(seconds) || seconds > MaxSeconds
            ? Unknown
            : (uint)Math.Round(Math.Max(seconds, 0) / UnitSeconds);
        writer.WriteBits(units, Bits);
    }

    /// <summary>NaN when unknown.</summary>
    public static double Read(ref BitReader reader)
    {
        var units = reader.ReadBits(Bits);
        return units == Unknown ? double.NaN : units * UnitSeconds;
    }
}
