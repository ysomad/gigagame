namespace Game.Simulation.Poses;

/// <summary>
/// Poses a player strikes on a key, for show: each a <see cref="PoseClip"/> on its own button. One starts on a new
/// press while the player stands still and holds until they move, crouch, jump, scope, reload or attack, or press its
/// key again (<see cref="PlayerAnimation"/>). The hitboxes take it too, like any clip.
/// </summary>
public static class Emotes
{
    /// <summary>
    /// The emote whose key is newly pressed in <paramref name="input"/>, with <paramref name="held"/> the buttons held
    /// last tick; <see cref="PoseClip.Idle"/> when none.
    /// </summary>
    public static PoseClip Pressed(in PlayerInput input, InputButtons held) =>
        input.Has(InputButtons.TPose) && (held & InputButtons.TPose) == 0 ? PoseClip.TPose : PoseClip.Idle;

    public static bool IsEmote(PoseClip clip) => clip is PoseClip.TPose;
}
