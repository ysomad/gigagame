namespace Game.Settings;

/// <summary>How the game window sits on its screen.</summary>
public enum DisplayMode
{
    /// <summary>A window of exactly the chosen resolution; it cannot be resized.</summary>
    Windowed,

    /// <summary>A borderless window covering the screen; the chosen resolution is what the world is drawn at.</summary>
    Borderless,

    /// <summary>Exclusive fullscreen: as borderless, but skips the desktop compositor where it can.</summary>
    Fullscreen,
}
