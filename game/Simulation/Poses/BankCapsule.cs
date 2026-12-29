using Game.Combat;
using Game.Combat.Hits;

using Godot;

namespace Game.Simulation.Poses;

/// <summary>
/// A hitbox capsule of a <see cref="PoseBank"/>: its body part, the bone it hangs on, its place in the bone's
/// frame (axis along y), half the length of its axis and its radius, in meters.
/// </summary>
public readonly record struct BankCapsule(BodyPart Part, int Bone, Transform3D Offset, float HalfLength, float Radius);
