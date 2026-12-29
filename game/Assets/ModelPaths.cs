using Game.Simulation;

namespace Game.Assets;

/// <summary>
/// The only place that knows model files and their bones and clips (Quaternius packs, CC0). A missing
/// model falls back to a box, so the game runs before the packs are imported. Every rig is mapped at
/// import to Godot's humanoid profile (a BoneMap in its import settings), so bones carry the profile's
/// names and every clip plays on every character.
/// </summary>
public static class ModelPaths
{
    private const string Folder = "res://Models/Quaternius/";
    private const string Library = Folder + "UniversalAnimationLibrary2/";

    /// <summary>The character's body material, colored per player; the joints keep theirs.</summary>
    public const string BodyMaterial = "M_Main";

    /// <summary>
    /// Clips made for the characters' skeleton, merged into one library and copied onto a character at load. On
    /// a clash of names, the earlier file wins. Both mannequins share the rig, so every clip plays on both.
    /// </summary>
    public static readonly string[] Animations =
    {
        Library + "UAL1_Standard.glb",
        Library + "UAL2_Standard.glb",
    };

    /// <summary>
    /// The first pistol's scene: the Ultimate Gun Pack model (barrel along +X in its file) turned to -Z, and
    /// markers for its sights and muzzle; see <see cref="Weapon"/>.
    /// </summary>
    public const string Pistol1 = "res://Assets/Weapons/Pistol1.tscn";

    /// <summary>
    /// The pistol placed in the character's hand by eye in the editor; see <see cref="WeaponHold"/>.
    /// </summary>
    public const string PistolHold = "res://Assets/PistolHold.tscn";

    /// <summary>
    /// A player's model: the mannequin the clips were made on or the female one on the same rig, imported at
    /// the hull's height, facing +Z (Godot's forward is -Z). Players tell apart by the color of its body
    /// material.
    /// </summary>
    public static string Character(BodyId body) => body switch
    {
        BodyId.Female => Library + "Mannequin_F.glb",
        _ => Library + "UAL2_Standard.glb",
    };

    /// <summary>
    /// The body's hitbox capsules placed on its bones by eye, one scene per body; see <see cref="Hitbox"/>.
    /// </summary>
    public static string HitboxRig(BodyId body) => body switch
    {
        BodyId.Female => "res://Assets/HitboxRigFemale.tscn",
        _ => "res://Assets/HitboxRigMale.tscn",
    };

    public const string HipsBone = "Hips";
    public const string NeckBone = "Neck";
    public const string LeftShoulderBone = "LeftShoulder";
    public const string RightShoulderBone = "RightShoulder";
    public const string UpperArmBone = "RightUpperArm";
    public const string LowerArmBone = "RightLowerArm";
    public const string HandBone = "RightHand";
    public const string LeftFootBone = "LeftFoot";
    public const string RightFootBone = "RightFoot";

    public const string RunClip = "Jog_Fwd";
    public const string SprintClip = "Sprint";
    public const string JumpStartClip = "NinjaJump_Start";
    public const string JumpClip = "NinjaJump_Idle";
    public const string JumpLandClip = "NinjaJump_Land";
    public const string CrouchIdleClip = "Crouch_Idle";
    public const string CrouchMoveClip = "Crouch_Fwd";
    public const string PistolIdleClip = "Pistol_Idle";
    public const string PistolAimClip = "Pistol_Aim_Neutral";
    public const string PistolReloadClip = "Pistol_Reload";
    public const string SlideStartClip = "Slide_Start";
    public const string SlideClip = "Slide";
    public const string SlideExitClip = "Slide_Exit";
    public const string DeathClip = "Death01";
    public const string GetUpClip = "LayToIdle";

    /// <summary>
    /// Held poses that need looping set by hand. Clips named <c>..._Loop</c> in the file are looped by the
    /// importer, which also drops that suffix: the names above are the imported ones.
    /// </summary>
    public static readonly string[] HeldClips = { PistolAimClip };

    /// <summary>Every clip the game plays; a missing one is warned about at load.</summary>
    public static readonly string[] UsedClips =
    {
        RunClip, SprintClip, JumpStartClip, JumpClip, JumpLandClip, CrouchIdleClip, CrouchMoveClip, PistolIdleClip,
        PistolAimClip, PistolReloadClip, SlideStartClip, SlideClip, SlideExitClip, DeathClip,
        GetUpClip,
    };
}
