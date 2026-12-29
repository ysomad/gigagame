using Game.Simulation;
using Game.Simulation.Poses;

using System;

using NUnit.Framework;

namespace Game.Tests.Simulation.Poses;

public class ClipStrideTests
{
    private const int Samples = 100;
    private const float Length = 1f;
    private const float Speed = 4f;

    /// <summary>
    /// A walk at <see cref="Speed"/>: each foot planted for the first half of its cycle, sliding back at
    /// ground speed, then lifted and swung forward; the right foot half a loop behind the left.
    /// </summary>
    private static ClipStride Walk()
    {
        var leftHeight = new float[Samples];
        var leftForward = new float[Samples];
        var rightHeight = new float[Samples];
        var rightForward = new float[Samples];
        for (var i = 0; i < Samples; i++)
        {
            (leftHeight[i], leftForward[i]) = Foot(i / (float)Samples);
            (rightHeight[i], rightForward[i]) = Foot((i / (float)Samples + 0.5f) % 1f);
        }

        return ClipStride.FromFeet(leftHeight, leftForward, rightHeight, rightForward, Length);
    }

    private static (float Height, float Forward) Foot(float phase)
    {
        var reach = Speed * Length / 4f;
        if (phase < 0.5f)
        {
            return (0.1f, reach - Speed * phase * Length);
        }

        var swing = (phase - 0.5f) * 2f;
        return (0.1f + 0.3f * MathF.Sin(swing * MathF.PI), -reach + 2f * reach * swing);
    }

    [Test]
    public void MeasuresTheSpeedThePlantedFootSlides()
    {
        Assert.That(Walk().Speed, Is.EqualTo(Speed).Within(0.01f));
    }

    [Test]
    public void KnowsWhereTheLeftFootLands()
    {
        Assert.That(LoopDistance(Walk().LeftDownFraction, 0f), Is.LessThan(0.05f));
    }

    [Test]
    public void FindsOneContactPerFootWhereItLands()
    {
        var stride = Walk();

        Assert.That(stride.ContactCount, Is.EqualTo(2));
        Assert.That(LoopDistance(stride.ContactAt(0), 0.5f), Is.LessThan(0.05f));
        Assert.That(LoopDistance(stride.ContactAt(1), 0f), Is.LessThan(0.05f));
    }

    private static float LoopDistance(float a, float b)
    {
        var distance = MathF.Abs(a - b) % Length;
        return MathF.Min(distance, Length - distance);
    }

    [Test]
    public void PlaysAtTheRateThatMatchesGroundSpeedWithinLimits()
    {
        var stride = Walk();

        Assert.That(stride.RateFor(Speed / 2f), Is.EqualTo(0.5f).Within(1e-5f));
        Assert.That(stride.RateFor(Speed * 1.5f), Is.EqualTo(1.5f).Within(1e-5f));
        Assert.That(stride.RateFor(0f), Is.EqualTo(ClipStride.MinRate));
        Assert.That(stride.RateFor(Speed * 10f), Is.EqualTo(ClipStride.MaxRate));
    }

    [Test]
    public void CrossesAContactForwardsBackwardsAndOverTheSeam()
    {
        var stride = Walk();
        var second = stride.ContactAt(1);

        Assert.That(stride.Crossed(second - 0.05f, second + 0.05f, forwards: true), Is.True);
        Assert.That(stride.Crossed(second + 0.05f, second - 0.05f, forwards: false), Is.True);
        Assert.That(stride.Crossed(0.95f, 0.05f, forwards: true), Is.True);
        Assert.That(stride.Crossed(0.1f, 0.3f, forwards: true), Is.False);
    }
}
