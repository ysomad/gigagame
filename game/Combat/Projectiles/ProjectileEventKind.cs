namespace Game.Combat.Projectiles;

public enum ProjectileEventKind : byte
{
    /// <summary>A projectile was fired: all of it, to everyone, its shooter too.</summary>
    Launched,

    /// <summary>It exploded at <see cref="ProjectileEvent.Position"/>, to everyone; hurt goes in hit events.</summary>
    Exploded,

    /// <summary>It is gone without exploding, its shooter having left: to everyone.</summary>
    Vanished,
}
