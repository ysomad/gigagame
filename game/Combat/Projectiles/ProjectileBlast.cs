using Game.Combat.Weapons;

using Godot;

namespace Game.Combat.Projectiles;

/// <summary>A projectile explosion due on screen: where, and of which weapon.</summary>
public readonly record struct ProjectileBlast(Vector3 Position, WeaponId Weapon);
