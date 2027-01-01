namespace Game.Characters;

/// <summary>
/// What the viewmodel scene's preview plays (<see cref="ViewmodelPose.Moment"/>). <see cref="Hold"/> stands still and
/// shows the saved nodes, to be dragged; the others play the game's motion on a copy of them.
/// </summary>
public enum ViewmodelAnimation
{
    Hold,
    Walk,
    Fire,
    Reload,
    Draw,
    Scope,
}
