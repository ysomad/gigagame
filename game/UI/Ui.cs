using System.Globalization;

using Godot;

namespace Game.UI;

/// <summary>
/// What code still needs of the interface's look: layouts are scenes (<c>UI/Theme.tres</c> holds the shared style).
/// </summary>
public static class Ui
{
    /// <summary>Kills and errors; the theme's <c>DangerTitleLabel</c> uses the same red.</summary>
    public static readonly Color Danger = new(1f, 0.25f, 0.35f);

    /// <summary>
    /// An icon <paramref name="width"/> by <paramref name="height"/> from SVG <paramref name="shapes"/>, at
    /// <paramref name="opacity"/>; sharp at every interface scale. For shapes code shares with the simulation (skills,
    /// strike); fixed icons are <c>.svg</c> files imported as DPITexture. Allocates: make once, keep.
    /// </summary>
    public static Texture2D Icon(string shapes, int width, int height, float opacity = 1f)
    {
        var svg = "<svg xmlns='http://www.w3.org/2000/svg' width='" + width.ToString(CultureInfo.InvariantCulture) +
            "' height='" + height.ToString(CultureInfo.InvariantCulture) + "'><g opacity='" +
            opacity.ToString(CultureInfo.InvariantCulture) + "'>" + shapes + "</g></svg>";
        return DpiTexture.CreateFromString(svg);
    }
}
