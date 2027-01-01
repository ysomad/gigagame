using Game.Simulation.Poses;

namespace Game.Simulation;

/// <summary>
/// The character a player plays as, picked in the settings before joining and kept for the match. Each has
/// its own model; the hitboxes (<see cref="PoseBank.Current"/>) and the hull are the same for all.
/// </summary>
public enum BodyId : byte
{
    Male,
    Female,
}
