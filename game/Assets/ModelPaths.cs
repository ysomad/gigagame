using Game.Combat.Weapons;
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
    [
        Library + "UAL1_Standard.glb",
        Library + "UAL2_Standard.glb",
    ];

    private const string GunsFolder = "res://Combat/Weapons/Guns/";

    /// <summary>
    /// Everything of one gun, in a folder named as its id: its class, model, grip and icon.
    /// </summary>
    public static string GunFolder(WeaponId id) => GunsFolder + id + "/";

    /// <summary>
    /// The gun's model scene: the Ultimate Gun Pack model (barrel along +X in its file) turned to -Z, and markers for
    /// its sights, muzzle and stock; long guns are imported at real size. See <see cref="Weapon"/>.
    /// </summary>
    public static string GunModel(WeaponId id) => GunFolder(id) + "Model.tscn";

    /// <summary>
    /// Every gun in first person, one child each: wrists on it and the eye at the hip; see
    /// <see cref="ViewmodelSetup"/>.
    /// </summary>
    public const string ViewmodelScene = "res://Combat/Weapons/Viewmodel.tscn";

    /// <summary>
    /// Every gun as other players see it, one child each: on the chest, wrists, elbows; see
    /// <see cref="WorldmodelSetup"/>.
    /// </summary>
    public const string WorldmodelScene = "res://Combat/Weapons/Worldmodel.tscn";

    /// <summary>The fingers' grips of both views, keyed on the worldmodel's character.</summary>
    public static string Grip(WeaponId id) => GunFolder(id) + "Grip.tres";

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
    /// The hitbox capsules placed by eye on the bones of <see cref="HitboxBody"/>'s character, one rig for every
    /// character, so all are hit alike; see <see cref="Characters.Hitbox"/>.
    /// </summary>
    public const string HitboxRig = "res://Characters/HitboxRig.tscn";

    /// <summary>The body whose character the hitbox rig is placed on: drawn, it matches the hitboxes exactly.</summary>
    public const BodyId HitboxBody = BodyId.Male;

    public const string HipsBone = "Hips";
    public const string SpineBone = "Spine";
    public const string UpperChestBone = "UpperChest";
    public const string HeadBone = "Head";
    public const string UpperArmBone = "RightUpperArm";
    public const string LowerArmBone = "RightLowerArm";
    public const string HandBone = "RightHand";
    public const string LeftUpperArmBone = "LeftUpperArm";
    public const string LeftLowerArmBone = "LeftLowerArm";
    public const string LeftHandBone = "LeftHand";
    public const string LeftUpperLegBone = "LeftUpperLeg";
    public const string LeftLowerLegBone = "LeftLowerLeg";
    public const string LeftFootBone = "LeftFoot";

    /// <summary>The fingers of each hand, thumb to little finger, each joint from the knuckle out.</summary>
    public static readonly string[][] RightFingerBones = FingerBones("Right");

    public static readonly string[][] LeftFingerBones = FingerBones("Left");
    public const string RightUpperLegBone = "RightUpperLeg";
    public const string RightFootBone = "RightFoot";

    private static string[][] FingerBones(string side) =>
    [
        [side + "ThumbMetacarpal", side + "ThumbProximal", side + "ThumbDistal"],
        [side + "IndexProximal", side + "IndexIntermediate", side + "IndexDistal"],
        [side + "MiddleProximal", side + "MiddleIntermediate", side + "MiddleDistal"],
        [side + "RingProximal", side + "RingIntermediate", side + "RingDistal"],
        [side + "LittleProximal", side + "LittleIntermediate", side + "LittleDistal"],
    ];

    public const string RunClip = "Jog_Fwd";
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
    public const string TPoseClip = "A_TPose";

    /// <summary>The strike's kick: built at load (<see cref="KickClip"/>), not in the animation files.</summary>
    public const string StrikeClip = "Kick";

    /// <summary>The clip the kick starts from: its first pose, the gun held.</summary>
    public const string KickBaseClip = PistolIdleClip;

    /// <summary>
    /// Held poses that need looping set by hand. Clips named <c>..._Loop</c> in the file are looped by the
    /// importer, which also drops that suffix: the names above are the imported ones.
    /// </summary>
    public static readonly string[] HeldClips = [PistolAimClip, TPoseClip];

    /// <summary>Every clip the game plays; a missing one is warned about at load.</summary>
    public static readonly string[] UsedClips =
    [
        RunClip, JumpStartClip, JumpClip, JumpLandClip, CrouchIdleClip, CrouchMoveClip, PistolIdleClip,
        PistolAimClip, PistolReloadClip, SlideStartClip, SlideClip, SlideExitClip, DeathClip,
        GetUpClip, StrikeClip, TPoseClip,
    ];
}
