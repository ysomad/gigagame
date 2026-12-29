using Game.Combat;
using Game.Combat.Hits;

using Godot;

namespace Game.Assets;

/// <summary>
/// One hitbox capsule of the character, placed by eye in a body's hitbox rig (<c>Assets/HitboxRigMale.tscn</c>,
/// <c>HitboxRigFemale.tscn</c>): a <see cref="CapsuleShape3D"/> under a <see cref="BoneAttachment3D"/> that names its
/// bone. Only data: at start <see cref="PoseBaker"/> reads its bone, place, size and <see cref="Part"/>, and samples it
/// through every clip. In the editor it shows in its part's color, the same as the in-game hitbox view.
/// </summary>
[Tool]
public partial class Hitbox : CollisionShape3D
{
    private const float Alpha = 0.3f;

    private static readonly Color HeadColor = new(1f, 0.2f, 0.2f, Alpha);
    private static readonly Color ChestColor = new(1f, 1f, 0.2f, Alpha);
    private static readonly Color HandsColor = new(0.2f, 0.6f, 1f, Alpha);
    private static readonly Color LegsColor = new(0.3f, 1f, 0.3f, Alpha);

    private BodyPart _part = BodyPart.Chest;

    /// <summary>Which part a shot into this capsule hits; each weapon does its own damage to each part.</summary>
    [Export]
    public BodyPart Part
    {
        get => _part;
        set
        {
            _part = value;
            DebugColor = ColorOf(value);
        }
    }

    /// <summary>The color a capsule of <paramref name="part"/> is drawn in, in the editor and the hitbox view.</summary>
    public static Color ColorOf(BodyPart part) => part switch
    {
        BodyPart.Head => HeadColor,
        BodyPart.Hands => HandsColor,
        BodyPart.Legs => LegsColor,
        _ => ChestColor,
    };

    public override void _Ready()
    {
        DebugColor = ColorOf(_part);
    }
}
