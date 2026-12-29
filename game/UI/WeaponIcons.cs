using Game.Combat.Weapons;

using Godot;

namespace Game.UI;

/// <summary>
/// Each weapon's icon for the kill feed and the weapon panel: its model's silhouette from the side, muzzle to the
/// right, white, baked from the model at build time (<see cref="Tools.WeaponIconBaker"/>) into <see cref="Folder"/>. A
/// weapon not baked (a build without Godot) shows a plain bar.
/// </summary>
public static class WeaponIcons
{
    public const int Width = 36;
    public const int Height = 16;

    /// <summary>Gitignored; filled after each build that changed a weapon.</summary>
    public const string Folder = "res://UI/Baked/";

    private const string StandIn = "<rect x='2' y='5' width='32' height='5' fill='#fff'/>";

    private static readonly Texture2D?[] Loaded = new Texture2D?[(int)WeaponCatalog.LastId + 1];

    public static string PathOf(WeaponId weapon) => Folder + weapon + ".tres";

    public static Texture2D Of(WeaponId weapon) => Loaded[(int)weapon] ??= Load(weapon);

    private static Texture2D Load(WeaponId weapon)
    {
        var path = PathOf(weapon);
        return ResourceLoader.Exists(path) && ResourceLoader.Load<Texture2D>(path) is { } baked
            ? baked
            : Ui.Icon(StandIn, Width, Height);
    }
}
