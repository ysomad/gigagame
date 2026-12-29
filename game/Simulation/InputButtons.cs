using System;

namespace Game.Simulation;

/// <summary>Buttons held during one tick. Add a flag here and the wire size follows.</summary>
[Flags]
public enum InputButtons : byte
{
    None = 0,
    Jump = 1 << 0,
    Crouch = 1 << 1,
    Fire = 1 << 2,
    Reload = 1 << 3,
    Scope = 1 << 4,
    Sprint = 1 << 5,
    All = Jump | Crouch | Fire | Reload | Scope | Sprint,
}
