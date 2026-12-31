using Game.Combat.Projectiles;

using NUnit.Framework;

namespace Game.Tests.Combat.Projectiles;

public class ProjectilePoolTests
{
    [Test]
    public void EachProjectileGetsTheNextIdAndAFreedPlaceIsReused()
    {
        var pool = new ProjectilePool();

        Assert.That(pool.TryAdd(new Projectile { Id = 99 }, out var first), Is.True);
        Assert.That(pool.TryAdd(default, out var second), Is.True);
        Assert.That((pool[first].Id, pool[second].Id, pool.Count), Is.EqualTo((0, 1, 2)));

        pool.Remove(first);
        Assert.That(pool.TryAdd(default, out var third), Is.True);
        Assert.That((third, pool[third].Id, pool.Count), Is.EqualTo((first, 2, 2)));
    }

    [Test]
    public void AFullPoolTakesNoMore()
    {
        var pool = new ProjectilePool();
        for (var i = 0; i < ProjectilePool.Capacity; i++)
        {
            Assert.That(pool.TryAdd(default, out _), Is.True);
        }

        Assert.That(pool.TryAdd(default, out _), Is.False);
    }
}
