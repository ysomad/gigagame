using System;

namespace Game.Net.Players;

/// <summary>A round trip smoothed over roughly the last 10 samples; the client and the server both keep one.</summary>
public struct SmoothedPing
{
    /// <summary>Weight of a new sample.</summary>
    public const double Smoothing = 0.1;

    private const double MillisecondsPerSecond = 1000.0;

    public bool HasValue { get; private set; }

    /// <summary>Milliseconds.</summary>
    public double Value { get; private set; }

    /// <summary>
    /// The network round trip of a message sent at <paramref name="sentSeconds"/> and answered at
    /// <paramref name="arrivedSeconds"/>, less the <paramref name="heldSeconds"/> the other end held it;
    /// NaN when the hold is unknown or the times do not add up.
    /// </summary>
    public static double RoundTripMilliseconds(double sentSeconds, double arrivedSeconds, double heldSeconds)
    {
        var seconds = arrivedSeconds - sentSeconds - heldSeconds;
        return double.IsNaN(seconds) || seconds < 0 ? double.NaN : seconds * MillisecondsPerSecond;
    }

    public void Add(double milliseconds)
    {
        Value = HasValue ? Value + (milliseconds - Value) * Smoothing : milliseconds;
        HasValue = true;
    }

    public void Clear()
    {
        HasValue = false;
        Value = 0;
    }
}
