using System.Collections.Generic;

using Godot;

namespace Game.Settings;

/// <summary>
/// The fixed resolutions a player picks from. Godot never changes the screen's video mode, so in the fullscreen
/// modes the window covers the screen and the resolution is the size the 3D world is drawn at; the interface stays
/// at the screen's own pixels. Windowed, the resolution is the window's size.
/// </summary>
public static class Resolutions
{
    /// <summary>Lowest 3D scale: 720p drawn on a 4K screen still fits.</summary>
    public const float MinScale = 0.25f;

    private const float AspectTolerance = 0.01f;

    /// <summary>16:9 and 16:10 sizes; the screen's own size is added in the fullscreen modes.</summary>
    public static readonly Vector2I[] Presets =
    {
        new(1280, 720), new(1366, 768), new(1600, 900), new(1920, 1080), new(2560, 1440), new(3840, 2160),
        new(1280, 800), new(1440, 900), new(1680, 1050), new(1920, 1200), new(2560, 1600),
    };

    /// <summary>
    /// Fills <paramref name="into"/> with the resolutions offered in <paramref name="mode"/>, smallest first:
    /// windowed, those that fit the <paramref name="usable"/> part of the screen; fullscreen, those of the
    /// <paramref name="screen"/>'s shape up to its size, and the screen's size.
    /// </summary>
    public static void Choices(DisplayMode mode, Vector2I screen, Vector2I usable, List<Vector2I> into)
    {
        into.Clear();
        foreach (var preset in Presets)
        {
            if (mode == DisplayMode.Windowed ? Fits(preset, usable) : Fits(preset, screen) && SameShape(preset, screen))
            {
                into.Add(preset);
            }
        }

        if (mode != DisplayMode.Windowed && !into.Contains(screen))
        {
            into.Add(screen);
        }

        if (into.Count == 0)
        {
            into.Add(usable);
        }

        into.Sort(static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
    }

    /// <summary>
    /// The choice closest to <paramref name="wanted"/> (a saved resolution, maybe from another screen); the largest
    /// when nothing was chosen yet (zero size).
    /// </summary>
    public static Vector2I Nearest(Vector2I wanted, List<Vector2I> choices)
    {
        var best = choices[choices.Count - 1];
        if (wanted == Vector2I.Zero)
        {
            return best;
        }

        var bestDistance = int.MaxValue;
        foreach (var choice in choices)
        {
            var distance = Mathf.Abs(choice.Y - wanted.Y) * 4 + Mathf.Abs(choice.X - wanted.X);
            if (distance < bestDistance)
            {
                best = choice;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>
    /// Scale the 3D world is drawn at in a <paramref name="window"/> so it has <paramref name="resolution"/>
    /// pixels, times the player's render scale.
    /// </summary>
    public static float Scale3D(Vector2I resolution, Vector2I window, float renderScale) =>
        Mathf.Clamp((float)resolution.Y / window.Y * renderScale, MinScale, 1f);

    private static bool Fits(Vector2I size, Vector2I into) => size.X <= into.X && size.Y <= into.Y;

    private static bool SameShape(Vector2I a, Vector2I b) =>
        Mathf.Abs((float)a.X / a.Y - (float)b.X / b.Y) <= AspectTolerance;
}
