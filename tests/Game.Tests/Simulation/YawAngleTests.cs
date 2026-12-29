using Game.Simulation;

using System;

using NUnit.Framework;

namespace Game.Tests.Simulation;

public class YawAngleTests
{
    [Test]
    public void RoundTripsThroughRadians()
    {
        for (var yaw = 0; yaw <= ushort.MaxValue; yaw += 997)
        {
            Assert.That(YawAngle.FromRadians(YawAngle.ToRadians((ushort)yaw)), Is.EqualTo(yaw));
        }
    }

    [Test]
    public void NegativeAnglesWrap()
    {
        Assert.That(YawAngle.FromRadians(-MathF.PI / 2), Is.EqualTo(YawAngle.FromRadians(MathF.PI * 1.5f)));
    }

    [Test]
    public void LerpTakesShorterArc()
    {
        Assert.That(YawAngle.Lerp(65000, 500, 0.5f), Is.EqualTo((ushort)((65000 + (500 + 65536 - 65000) / 2) % 65536)));
    }
}
