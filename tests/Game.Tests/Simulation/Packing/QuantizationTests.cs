using Game.Movement;
using Game.Net.Messages;
using Game.Net.Protocol;
using Game.Simulation;
using Game.Simulation.Packing;

using NUnit.Framework;

namespace Game.Tests.Simulation.Packing;

public class QuantizationTests
{
    [TestCase(0f)]
    [TestCase(1.2345f)]
    [TestCase(-31.999f)]
    [TestCase(1023.9f)]
    public void SnapIsIdempotent(float value)
    {
        var once = Quantization.Snap(value, StateQuantization.PositionLimit, StateQuantization.PositionBits);
        var twice = Quantization.Snap(once, StateQuantization.PositionLimit, StateQuantization.PositionBits);

        Assert.That(twice, Is.EqualTo(once));
    }

    [Test]
    public void ZeroIsExact()
    {
        Assert.That(Quantization.Snap(0f, StateQuantization.VelocityLimit, StateQuantization.VelocityBits), Is.Zero);
    }

    [Test]
    public void OutOfRangeAndNaNAreClamped()
    {
        Assert.That(Quantization.Snap(5000f, 10f, 8), Is.EqualTo(10f));
        Assert.That(Quantization.Snap(float.NaN, 10f, 8), Is.Zero);
    }

    [Test]
    public void SnapTowardPicksTheStepOnThatSide()
    {
        var step = 10f / Quantization.MaxStep(8);
        var between = step * 3.4f;

        Assert.That(Quantization.Snap(between, 10f, 8), Is.EqualTo(Quantization.FromSteps(3, 10f, 8)));
        Assert.That(Quantization.SnapToward(between, 100f, 10f, 8), Is.EqualTo(Quantization.FromSteps(4, 10f, 8)));
        Assert.That(Quantization.SnapToward(between, -100f, 10f, 8), Is.EqualTo(Quantization.FromSteps(3, 10f, 8)));
    }

    [Test]
    public void MovementFitsQuantizationLimits()
    {
        Assert.That(MovementSettings.MaxSpeed, Is.LessThan(StateQuantization.VelocityLimit));
        var positionStep = StateQuantization.PositionLimit / Quantization.MaxStep(StateQuantization.PositionBits);
        Assert.That(MovementSettings.SkinWidth, Is.GreaterThan(positionStep), "snapping must not reach walls");
    }

    [Test]
    public void FullSnapshotFitsOnePacket()
    {
        var players = new PlayerState[MatchLimits.MaxPlayers];
        var buffer = new byte[PacketLimits.MaxPacketBytes];
        var writer = new BitWriter(buffer);
        // Every player is written with the owner part: bigger than any real snapshot.
        SnapshotMessage.Write(
            ref writer, long.MaxValue, 0, HoldTime.MaxSeconds, players, new int[MatchLimits.MaxPlayers], 0);

        Assert.That(writer.HasOverflowed, Is.False);
    }
}
