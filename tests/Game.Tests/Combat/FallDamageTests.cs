using Game.Combat;
using Game.Combat.Weapons;
using Game.Movement;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat;

public class FallDamageTests
{
    [Test]
    public void FallingAndJumpingDoNoHarm()
    {
        var gravityTick = MovementSettings.Gravity * Game.Simulation.SimulationRate.TickDt;
        Assert.That(FallDamage.Damage(-10f, -10f - gravityTick), Is.Zero, "in the air");
        Assert.That(FallDamage.Damage(0f, MovementSettings.JumpSpeed), Is.Zero, "a jump");
    }

    [TestCase(8f, false)]
    [TestCase(24f, true)]
    public void ADropHurtsByItsHeight(float meters, bool kills)
    {
        var landing = -MathF.Sqrt(2f * MovementSettings.Gravity * meters);
        var damage = FallDamage.Damage(landing, 0f);

        Assert.That(damage >= WeaponSettings.MaxHealth, Is.EqualTo(kills), $"{damage} from {meters} m");
    }

    [Test]
    public void ABoxyardWallIsSafeToDropFromAndAPillarBreaksTheFallFromTheSkySpawn()
    {
        // Wall and pillar tops are at 8 m; the sky spawn is at 24 m, its pillar 16 m below it.
        Assert.That(FallDamage.Damage(-MathF.Sqrt(2f * MovementSettings.Gravity * 8f), 0f), Is.Zero);
        var ontoPillar = FallDamage.Damage(-MathF.Sqrt(2f * MovementSettings.Gravity * 16f), 0f);
        Assert.That(ontoPillar, Is.InRange(1, WeaponSettings.MaxHealth - 1));
    }

    [Test]
    public void BelowTheMapIsOut()
    {
        Assert.That(FallDamage.IsOutOfMap(new Vector3(0f, -60f, 0f)), Is.True);
        Assert.That(FallDamage.IsOutOfMap(new Vector3(0f, -1f, 0f)), Is.False);
    }
}
