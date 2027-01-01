using System;

using Game.Simulation;
using Game.Simulation.Packing;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Simulation.Packing;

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

    [Test]
    public void TowardFacesTheHorizontalDirection()
    {
        Assert.That(YawAngle.Toward(new Vector3(0f, 5f, -1f)), Is.Zero);
        Assert.That(YawAngle.Toward(Vector3.Left), Is.EqualTo(16384));
        Assert.That(YawAngle.Toward(Vector3.Back), Is.EqualTo(32768));
        Assert.That(YawAngle.Toward(Vector3.Right), Is.EqualTo(49152));
    }
}
