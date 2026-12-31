using Game.Combat;
using Game.Combat.Projectiles;

namespace Game.Client;

/// <summary>
/// An attack the own prediction made, to show at once: its kind, the tick it was made on and what the step
/// worked out for it (its spread in degrees, whether scoped), so its tracers go where the server's rays will; a shot
/// of a weapon firing projectiles, the projectile the server will launch (<see cref="Projectile.FireTick"/> set).
/// </summary>
public readonly record struct OwnAttack(
    AttackKind Kind, long Tick, float Spread, bool Scoped, Projectile Projectile = default)
{
    public bool HasProjectile => Projectile.FireTick != 0;
}
