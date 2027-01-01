using System;

namespace Game.Simulation;

/// <summary>Buttons held during one tick. Add a flag here and the wire size follows.</summary>
[Flags]
public enum InputButtons : ushort
{
    None = 0,
    Jump = 1 << 0,
    Crouch = 1 << 1,
    Fire = 1 << 2,
    Reload = 1 << 3,
    Scope = 1 << 4,
    Slide = 1 << 5,

    /// <summary>The held weapon's skill.</summary>
    Skill = 1 << 6,

    /// <summary>A press takes the primary weapon in hand.</summary>
    PrimarySlot = 1 << 7,

    /// <summary>A press takes the pistol in hand.</summary>
    SecondarySlot = 1 << 8,

    /// <summary>A press picks up the weapon in reach.</summary>
    Use = 1 << 9,

    /// <summary>A press strikes whoever is in reach with whatever is in hand.</summary>
    Strike = 1 << 10,

    /// <summary>A press strikes a T-pose, standing still; another press ends it (<see cref="Poses.Emotes"/>).</summary>
    TPose = 1 << 11,

    All = Jump | Crouch | Fire | Reload | Scope | Slide | Skill | PrimarySlot | SecondarySlot | Use | Strike | TPose,
}
