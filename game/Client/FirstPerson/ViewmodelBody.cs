using Godot;

namespace Game.Client.FirstPerson;

/// <summary>
/// Where the first-person arms start, in view space, as placed in <see cref="Viewmodel"/>'s scene: both shoulders and
/// the points the elbows bend toward. The body's, so every gun shares them.
/// </summary>
public readonly record struct ViewmodelBody(Vector3 Shoulder, Vector3 Pole, Vector3 LeftShoulder, Vector3 LeftPole);
