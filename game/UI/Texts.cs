using Game.Net.Messages;

using System.Globalization;

namespace Game.UI;

/// <summary>
/// Every text the player sees, and the one helper that puts values into them.
/// TODO: translate. M4 keeps plain English here; before release these go through translation files.
/// </summary>
public static class Texts
{
    public const string Title = "gigagame";
    public const string Address = "Server address";
    public const string Port = "Port";
    public const string Name = "Name";
    public const string Body = "Character";

    /// <summary>One per <see cref="Simulation.BodyId"/>, in its order.</summary>
    public static readonly string[] Bodies = { "Male", "Female" };
    public const string Connect = "Connect";
    public const string LoadingMap = "Loading the map.";
    public const string Quit = "Quit";
    public const string ErrorTitle = "Error";
    public const string Copy = "Copy";
    public const string Close = "Close";
    public const string Resume = "Resume";
    public const string Disconnect = "Disconnect";
    public const string Settings = "Settings";
    public const string Sensitivity = "Mouse sensitivity";
    public const string FieldOfView = "Field of view";
    public const string DisplayMode = "Display mode";
    public const string Resolution = "Resolution";

    /// <summary>One per <see cref="Settings.DisplayMode"/>, in its order.</summary>
    public static readonly string[] DisplayModes = { "Windowed", "Borderless", "Fullscreen" };
    public const string MasterVolume = "Master volume";
    public const string EffectsVolume = "Effects volume";
    public const string InterfaceVolume = "Interface volume";
    public const string Reloading = "Reloading";
    public const string GameTab = "Game";
    public const string GraphicsTab = "Graphics";
    public const string AudioTab = "Audio";
    public const string ShowFps = "Show frames per second";
    public const string ShowPing = "Show ping and packet loss";
    public const string Preset = "Preset";
    public const string RenderScale = "Render scale";
    public const string Msaa = "Multisample anti-aliasing";
    public const string ScreenSpaceAA = "Screen anti-aliasing";
    public const string Shadows = "Shadows";
    public const string AmbientOcclusion = "Ambient occlusion";
    public const string IndirectLight = "Indirect light";
    public const string Glow = "Glow";
    public const string Brightness = "Brightness";
    public const string ViewmodelFov = "Weapon field of view";
    public static readonly string[] Presets = { "Low", "Medium", "High", "Ultra" };
    public static readonly string[] Qualities = { "Off", "Low", "Medium", "High" };
    public static readonly string[] MsaaLevels = { "Off", "2x", "4x", "8x" };
    public static readonly string[] ScreenSpaceAAModes = { "Off", "FXAA", "SMAA" };
    public const string Pistol = "Pistol";
    public const string Revolver = "Revolver";
    public const string AssaultRifle = "Assault rifle";
    public const string BattleRifle = "Battle rifle";
    public const string Bullpup = "Bullpup";
    public const string Shotgun = "Shotgun";
    public const string SniperRifle = "Sniper rifle";
    public const string ExplosionSkill = "Explode";
    public const string PrimaryKey = "1";
    public const string SecondaryKey = "2";
    public const string SkillKey = "F";
    public const string StrikeKey = "Q";
    public const string Strike = "Strike";
    public const string UseKey = "E";
    public const string PickUp = "Pick up";
    public const string BadPort = "The port must be a number from 1 to 65535.";
    public const string ConnectionLost = "The connection to the server was lost.";
    public const string CouldNotConnect = "Could not reach the server.";
    public const string ServerDidNotAnswer = "The server did not answer.";
    public const string ServerFull = "The server is full.";
    public const string VersionMismatch = "The server runs a different version of the game.";
    public const string MapMissing = "The server plays a map this game does not have.";
    public const string UnknownPlayer = "someone";
    public const string PlayerColumn = "Player";
    public const string KillsColumn = "K";
    public const string DeathsColumn = "D";
    public const string AssistsColumn = "A";
    public const string KillDeathColumn = "K/D";
    public const string PingColumn = "Ping";

    private const string AmmoTemplate = "{0} / {1}";
    private const string RespawnTemplate = "Respawn in {0}";
    private const string ValueTemplate = "{0}";
    private const string FpsTemplate = "{0} FPS";
    private const string NetworkTemplate = "{0} ms  {1}% loss";
    private const string SizeTemplate = "{0} x {1}";
    private const string RatioTemplate = "{0:0.0}";
    private const string PingTemplate = "{0} ms";
    private const string ConnectingToTemplate = "Connecting to {0}:{1}.";
    private const string CouldNotConnectTemplate = "Could not reach the server: {0}";
    private const string ErrorTemplate = "Something went wrong: {0}";

    public static string Health(int health) => Format(ValueTemplate, health);

    public static string Ammo(int ammo, int magazine) => Format(AmmoTemplate, ammo, magazine);

    public static string Fps(int framesPerSecond) => Format(FpsTemplate, framesPerSecond);

    public static string Network(int pingMilliseconds, int lossPercent) =>
        Format(NetworkTemplate, pingMilliseconds, lossPercent);

    public static string Size(int width, int height) => Format(SizeTemplate, width, height);

    public static string Count(int value) => Format(ValueTemplate, value);

    /// <summary>One decimal: 2.5.</summary>
    public static string Ratio(float value) => Format(RatioTemplate, value);

    public static string Ping(int milliseconds) => Format(PingTemplate, milliseconds);

    public static string RespawnIn(int seconds) => Format(RespawnTemplate, seconds);

    public static string ConnectingTo(string host, int port) => Format(ConnectingToTemplate, host, port);

    /// <summary>A failed connect with its error as it came.</summary>
    public static string CouldNotConnectBecause(string error) => Format(CouldNotConnectTemplate, error);

    /// <summary>An unexpected error with its message as it came.</summary>
    public static string Error(string message) => Format(ErrorTemplate, message);

    public static string Rejected(RejectReason reason) =>
        reason == RejectReason.ServerFull ? ServerFull : VersionMismatch;

    /// <summary>The one place values go into a text. Allocates: call on change, not per frame.</summary>
    private static string Format(string template, params object[] values) =>
        string.Format(CultureInfo.InvariantCulture, template, values);
}
