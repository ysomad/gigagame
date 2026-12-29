using Game.Combat;
using Game.Combat.Hits;

using Godot;

namespace Game.Assets;

/// <summary>A hitbox capsule of the rig: its part, its bone, and its place in the bone's frame.</summary>
public readonly record struct RigCapsule(BodyPart Part, int Bone, Transform3D Offset, float Radius, float Height);
