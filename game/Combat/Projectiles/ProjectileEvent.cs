using Godot;

namespace Game.Combat.Projectiles;

/// <summary>
/// A reliable projectile event. A launch carries the whole <see cref="Projectile"/>; an explosion or a vanishing only
/// its id and where it ended.
/// </summary>
public readonly record struct ProjectileEvent(ProjectileEventKind Kind, Projectile Projectile, Vector3 Position);
