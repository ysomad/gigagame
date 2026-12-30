using Game.Characters;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Characters;

public class ForearmRollTests
{
    [Test]
    public void TwistOfATurnAboutTheAxisIsTheWholeTurn()
    {
        var axis = new Vector3(0.3f, 1f, -0.2f).Normalized();
        var turn = new Quaternion(axis, 1.1f);

        var twist = ForearmRoll.Twist(turn, axis);

        Assert.That(twist.AngleTo(turn), Is.LessThan(1e-4f));
    }

    [Test]
    public void TwistOfABendAcrossTheAxisIsNone()
    {
        var bend = new Quaternion(Vector3.Right, 0.8f);

        var twist = ForearmRoll.Twist(bend, Vector3.Up);

        Assert.That(twist.AngleTo(Quaternion.Identity), Is.LessThan(1e-4f));
    }

    [Test]
    public void BendLeftAfterTheTwistHasNoTurnAboutTheAxis()
    {
        var turn = new Quaternion(Vector3.Up, 0.9f) * new Quaternion(Vector3.Forward, 0.5f);

        var bend = turn * ForearmRoll.Twist(turn, Vector3.Up).Inverse();

        Assert.That(ForearmRoll.Twist(bend, Vector3.Up).AngleTo(Quaternion.Identity), Is.LessThan(1e-4f));
    }
}
