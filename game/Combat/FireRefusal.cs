namespace Game.Combat;

/// <summary>Why the pistol does not fire.</summary>
public enum FireRefusal : byte
{
    None,
    Dead,
    Reloading,
    Cooldown,
    Empty,
}
