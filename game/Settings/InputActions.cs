using Godot;

namespace Game.Settings;

/// <summary>
/// The input map's actions, bound in project.godot to physical keys, so a layout moves no key. Names are cached
/// once: a string passed to <see cref="Input"/> would make a new <see cref="StringName"/> every call.
/// </summary>
public static class InputActions
{
    public static readonly StringName MoveForward = "move_forward";
    public static readonly StringName MoveBack = "move_back";
    public static readonly StringName MoveLeft = "move_left";
    public static readonly StringName MoveRight = "move_right";
    public static readonly StringName Jump = "jump";
    public static readonly StringName Slide = "slide";
    public static readonly StringName Crouch = "crouch";
    public static readonly StringName Fire = "fire";
    public static readonly StringName Scope = "scope";
    public static readonly StringName Reload = "reload";
    public static readonly StringName Skill = "skill";
    public static readonly StringName Use = "use";
    public static readonly StringName Strike = "strike";
    public static readonly StringName TPose = "tpose";
    public static readonly StringName PrimarySlot = "primary_slot";
    public static readonly StringName SecondarySlot = "secondary_slot";
    public static readonly StringName Scoreboard = "scoreboard";

    /// <summary>The key of the action's first binding, as the keyboard's layout prints it; empty if unbound.</summary>
    public static string KeyLabel(StringName action)
    {
        foreach (var inputEvent in InputMap.ActionGetEvents(action))
        {
            if (inputEvent is InputEventKey key)
            {
                return OS.GetKeycodeString(key.Keycode != Key.None ? key.Keycode : FromPhysical(key.PhysicalKeycode));
            }
        }

        return string.Empty;
    }

    /// <summary>The key the layout puts on <paramref name="physical"/>; itself when headless, with no layout.</summary>
    private static Key FromPhysical(Key physical) =>
        DisplayServer.GetName() == "headless" ? physical : DisplayServer.KeyboardGetKeycodeFromPhysical(physical);
}
