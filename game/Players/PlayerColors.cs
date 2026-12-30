using Game.Simulation;

using System;

using Godot;

namespace Game.Players;

/// <summary>
/// The colors players' bodies are drawn in. The server gives each player one nobody else in the match has
/// (<see cref="FreeIndex"/>) and sends its index once, with the name; there are at least as many as players.
/// None is white: the kill feed marks the own player with it.
/// </summary>
public static class PlayerColors
{
    /// <summary>Most colors there can be: the wire width of an index and the bits of a taken mask.</summary>
    public const int MaxColors = FreeIndex.MaxCount;

    private const float Saturation = 0.85f;
    private const float Value = 0.95f;

    // Every 30 degrees of hue; neighbors in the list are far apart on the wheel.
    private static readonly Color[] All =
    {
        Hue(30), Hue(210), Hue(0), Hue(120), Hue(60), Hue(270),
        Hue(180), Hue(330), Hue(90), Hue(240), Hue(150), Hue(300),
    };

    public static ReadOnlySpan<Color> Colors => All;

    public static int Count => All.Length;

    public static Color At(int index) => All[index];

    private static Color Hue(float degrees) => Color.FromHsv(degrees / 360f, Saturation, Value);
}
