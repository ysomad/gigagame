using Game.Simulation;

namespace Game.Controls;

/// <summary>
/// Fire and scope from the mouse. macOS reports a left click with Ctrl held as a right click, and Ctrl
/// crouches, so there, while Ctrl is held, a right click fires and scoping waits for Ctrl to be let go.
/// </summary>
public static class MouseButtons
{
    public static InputButtons Of(bool left, bool right, bool ctrl, bool macOS)
    {
        if (macOS && ctrl)
        {
            return left || right ? InputButtons.Fire : InputButtons.None;
        }

        var buttons = left ? InputButtons.Fire : InputButtons.None;
        return buttons | (right ? InputButtons.Scope : InputButtons.None);
    }
}
