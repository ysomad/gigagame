using Godot;

namespace Game.Effects;

/// <summary>Glowing grey-box meshes for placeholders until real models are imported.</summary>
public static class Neon
{
    private static StandardMaterial3D Material(Color color, float glow)
    {
        return new StandardMaterial3D
        {
            AlbedoColor = color,
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = glow,
            Transparency = color.A < 1f
                ? BaseMaterial3D.TransparencyEnum.Alpha
                : BaseMaterial3D.TransparencyEnum.Disabled,
        };
    }

    public static MeshInstance3D Box(Vector3 size, Color color, float glow = 0.6f)
    {
        return new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = Material(color, glow),
        };
    }
}
