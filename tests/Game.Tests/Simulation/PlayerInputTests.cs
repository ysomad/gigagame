using Game.Simulation;
using Game.Simulation.Packing;

using System;

using NUnit.Framework;

namespace Game.Tests.Simulation;

public class PlayerInputTests
{
    [Test]
    public void PitchIsClampedToStraightUpAndDown()
    {
        Assert.That(new PlayerInput(1, 0, 0, 0, short.MaxValue).Pitch, Is.EqualTo(PitchAngle.Max));
        Assert.That(new PlayerInput(1, 0, 0, 0, short.MinValue).Pitch, Is.EqualTo(-PitchAngle.MaxDown));
    }

    [Test]
    public void UnknownButtonsAreDropped()
    {
        var input = new PlayerInput(1, 0, 0, 0, 0, (InputButtons)0xFFFF);

        Assert.That(input.Buttons, Is.EqualTo(InputButtons.All));
    }

    [Test]
    public void WithTickKeepsEverythingElse()
    {
        var input = new PlayerInput(1, 5, -6, 700, -800, InputButtons.Jump).WithTick(9);

        Assert.That(input.Tick, Is.EqualTo(9));
        Assert.That(input.Forward, Is.EqualTo(5));
        Assert.That(input.Right, Is.EqualTo(-6));
        Assert.That(input.Yaw, Is.EqualTo(700));
        Assert.That(input.Pitch, Is.EqualTo(-800));
        Assert.That(input.Jump, Is.True);
    }

    [Test]
    public void AllHoldsEveryButton()
    {
        var every = InputButtons.None;
        foreach (var name in Enum.GetNames(typeof(InputButtons)))
        {
            if (name != nameof(InputButtons.All))
            {
                every |= Enum.Parse<InputButtons>(name);
            }
        }

        Assert.That(InputButtons.All, Is.EqualTo(every));
    }

    [Test]
    public void PitchRadiansRoundTrip()
    {
        Assert.That(PitchAngle.FromRadians(PitchAngle.ToRadians(1234)), Is.EqualTo(1234));
        Assert.That(PitchAngle.FromRadians(MathF.PI), Is.EqualTo(PitchAngle.Max));
        Assert.That(PitchAngle.ToRadians(PitchAngle.Max), Is.EqualTo(MathF.PI / 2f).Within(1e-6f));
    }

    [Test]
    public void PitchStopsSeventyDegreesDown()
    {
        Assert.That(PitchAngle.ToRadians(PitchAngle.MaxDown), Is.EqualTo(70f * MathF.PI / 180f).Within(1e-3f));
        Assert.That(PitchAngle.FromRadians(-MathF.PI / 2f), Is.EqualTo(-PitchAngle.MaxDown));
    }
}
