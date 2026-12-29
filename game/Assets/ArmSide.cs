namespace Game.Assets;

/// <summary>Which arm reaches for a weapon: the right holds the grip, the left the foregrip.</summary>
public enum ArmSide : byte
{
    Right,
    Left,
}

/// <summary>Each side's bones in the humanoid profile.</summary>
public static class ArmSides
{
    public static string UpperArm(ArmSide side) =>
        side == ArmSide.Left ? ModelPaths.LeftUpperArmBone : ModelPaths.UpperArmBone;

    public static string LowerArm(ArmSide side) =>
        side == ArmSide.Left ? ModelPaths.LeftLowerArmBone : ModelPaths.LowerArmBone;

    public static string Hand(ArmSide side) => side == ArmSide.Left ? ModelPaths.LeftHandBone : ModelPaths.HandBone;

    /// <summary>
    /// <paramref name="side"/>'s fingers, thumb to little finger, each joint from the knuckle out, in the humanoid
    /// profile.
    /// </summary>
    public static string[][] Fingers(ArmSide side) =>
        side == ArmSide.Left ? ModelPaths.LeftFingerBones : ModelPaths.RightFingerBones;
}
