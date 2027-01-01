using System;

using Game.Combat;
using Game.Combat.Hits;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Combat.Hits;

public class PelletPatternTests
{
    private static readonly Vector3 Aim = Game.Combat.Aim.Direction(12000, 1500);

    [Test]
    public void OnePelletFliesDownTheAim()
    {
        Assert.That(PelletPattern.Direction(Aim, 0, 1, 4f), Is.EqualTo(Aim));
        Assert.That(PelletPattern.Direction(Aim, 0, 10, 4f), Is.EqualTo(Aim));
    }

    [Test]
    public void PelletsStayWithinTheSpreadAndAreUnitLength()
    {
        const float spread = 4f;
        for (var i = 1; i < 10; i++)
        {
            var direction = PelletPattern.Direction(Aim, i, 10, spread);
            var degrees = Mathf.RadToDeg(MathF.Acos(Math.Clamp(direction.Dot(Aim), -1f, 1f)));

            Assert.That(direction.Length(), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(degrees, Is.GreaterThan(spread * 0.4f).And.LessThanOrEqualTo(spread + 1e-3f), $"pellet {i}");
        }
    }

    [Test]
    public void PatternIsTheSameEveryShotAndPelletsDiffer()
    {
        var first = PelletPattern.Direction(Aim, 3, 10, 4f);
        Assert.That(PelletPattern.Direction(Aim, 3, 10, 4f), Is.EqualTo(first));
        Assert.That(PelletPattern.Direction(Aim, 4, 10, 4f), Is.Not.EqualTo(first));
    }

    [Test]
    public void StraightUpStillSpreads()
    {
        var direction = PelletPattern.Direction(Vector3.Up, 2, 10, 4f);
        Assert.That(direction.IsFinite(), Is.True);
        Assert.That(direction, Is.Not.EqualTo(Vector3.Up));
    }
}
