namespace Game.Combat.Weapons;

/// <summary>
/// A weapon's starting projectile, in meters, seconds and hit points, for its <see cref="WeaponStats"/>: how it flies
/// and how it explodes. Without one the weapon fires rays.
/// </summary>
public sealed record ProjectileStats(
    float Speed = 0f,
    float Radius = 0f,
    double Lifetime = 0,
    int DirectDamage = 0,
    int SplashDamage = 0,
    float SplashRadius = 0f,
    float SelfDamageScale = 1f,
    float Knockback = 0f,
    float SelfKnockbackScale = 1f);
