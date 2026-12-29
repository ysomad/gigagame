using Game.Settings;

using System.Globalization;

using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// The editor's first-person previews (<see cref="Viewmodel"/>'s scene and the hold benches). Game look off: the
/// imported materials, so the 3D view shows the arms and gun where they are and markers can be dragged against them,
/// and the preview camera sees the weapon at the weapon field of view, as the game draws it. Game look on: the game's
/// shader and both fields of view, so through the preview camera the frame is the game's, with a floor and boxes
/// standing in for the world; seen from anywhere else it is warped, as the shader draws for the eye alone.
/// </summary>
public static class ViewmodelPreview
{
    /// <summary>The names of the two field-of-view properties a preview exports.</summary>
    public static readonly StringName WorldFov = "WorldFov";

    public static readonly StringName WeaponFov = "WeaponFov";

    /// <summary>The settings' own defaults.</summary>
    public static readonly float DefaultWorldFov = new GameSettings().Fov;

    public static readonly float DefaultWeaponFov = new GraphicsSettings().ViewmodelFov;

    private const float EyeHeight = 1.6f;
    private static readonly Color BackdropColor = new(0.6f, 0.62f, 0.65f);

    /// <summary>For <c>_ValidateProperty</c>: the field-of-view sliders go as far as the settings menu's.</summary>
    public static void LimitFov(Godot.Collections.Dictionary property)
    {
        var name = property["name"].AsStringName();
        if (name == WorldFov)
        {
            property["hint_string"] = Range(GameSettings.MinFov, GameSettings.MaxFov);
        }
        else if (name == WeaponFov)
        {
            property["hint_string"] = Range(GraphicsSettings.MinViewmodelFov, GraphicsSettings.MaxViewmodelFov);
        }
    }

    /// <summary>
    /// The preview camera as the game's: the world's field of view across, or the weapon's up and down.
    /// </summary>
    public static void Aim(Camera3D camera, bool gameLook, float worldFov, float weaponFov)
    {
        var keep = gameLook ? Camera3D.KeepAspectEnum.Width : Camera3D.KeepAspectEnum.Height;
        var fov = gameLook ? worldFov : weaponFov;
        if (camera.KeepAspect != keep || !Mathf.IsEqualApprox(camera.Fov, fov))
        {
            camera.KeepAspect = keep;
            camera.Fov = fov;
        }

        if (gameLook && !Mathf.IsEqualApprox(ViewmodelMaterial.Fov, weaponFov))
        {
            ViewmodelMaterial.SetFov(weaponFov);
        }
    }

    /// <summary>
    /// The game's shader on everything drawn under <paramref name="root"/>, or the imported materials.
    /// </summary>
    public static void Look(Node root, bool gameLook)
    {
        if (gameLook)
        {
            ViewmodelMaterial.Apply(root);
        }
        else
        {
            ViewmodelMaterial.Remove(root);
        }
    }

    /// <summary>A floor under the eye and a few boxes ahead, in view space, for the world's field of view.</summary>
    public static Node3D Backdrop()
    {
        var backdrop = new Node3D { Name = "Backdrop" };
        var material = new StandardMaterial3D { AlbedoColor = BackdropColor };
        backdrop.AddChild(Box(new Vector3(40f, 0.1f, 40f), new Vector3(0f, -EyeHeight - 0.05f, 0f), material));
        backdrop.AddChild(Box(Vector3.One, new Vector3(-2f, -EyeHeight + 0.5f, -6f), material));
        backdrop.AddChild(Box(new Vector3(1f, 2f, 1f), new Vector3(3f, -EyeHeight + 1f, -10f), material));
        backdrop.AddChild(Box(Vector3.One, new Vector3(0.5f, -EyeHeight + 0.5f, -16f), material));
        return backdrop;
    }

    private static MeshInstance3D Box(Vector3 size, Vector3 position, Material material) => new()
    {
        Mesh = new BoxMesh { Size = size },
        Position = position,
        MaterialOverride = material,
    };

    private static string Range(float min, float max) =>
        min.ToString(CultureInfo.InvariantCulture) + "," + max.ToString(CultureInfo.InvariantCulture) + ",1";
}
