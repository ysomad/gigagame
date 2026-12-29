using Game.Combat.Weapons;

using Godot;

namespace Game.Combat.Pickups;

/// <summary>A weapon lying on the map: <see cref="Position"/> is the ground under it.</summary>
public readonly record struct WeaponPickup(Vector3 Position, WeaponId Weapon);
