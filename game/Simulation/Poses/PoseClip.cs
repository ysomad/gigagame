namespace Game.Simulation.Poses;

/// <summary>
/// The clips a player's body plays, as the simulation knows them. Which file clip each one is lives with
/// the character (<c>CharacterModel.ClipName</c>); the held weapon's type picks the idle, aim and reload.
/// </summary>
public enum PoseClip : byte
{
    Idle,
    Aim,
    Reload,
    Run,
    Jump,
    CrouchIdle,
    CrouchMove,
    SlideStart,
    Slide,
    SlideExit,
    JumpStart,
    JumpLand,
    Death,
    GetUp,

    /// <summary>A strike, played once over the whole body, moving or not.</summary>
    Strike,

    /// <summary>An emote: arms straight out, held while the player stands still (<see cref="Emotes"/>).</summary>
    TPose,
}
