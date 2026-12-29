using Game.Combat;
using Game.Combat.Scores;
using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Combat.Scores;

public class ScoringTests
{
    [Test]
    public void EverySlotFitsTheMask()
    {
        Assert.That(MatchLimits.MaxPlayers, Is.LessThanOrEqualTo(31));
    }

    [Test]
    public void WhoeverHurtTheVictimButTheKillerGetsAnAssist()
    {
        var damagedBy = Scoring.WithDamageFrom(0, 1);
        damagedBy = Scoring.WithDamageFrom(damagedBy, 4);

        Assert.That(Scoring.IsAssist(damagedBy, 4, killerSlot: 1), Is.True);
        Assert.That(Scoring.IsAssist(damagedBy, 1, killerSlot: 1), Is.False, "the killer");
        Assert.That(Scoring.IsAssist(damagedBy, 2, killerSlot: 1), Is.False, "never hurt the victim");
    }

    [Test]
    public void HurtingTwiceIsOneAssist()
    {
        var once = Scoring.WithDamageFrom(0, 3);

        Assert.That(Scoring.WithDamageFrom(once, 3), Is.EqualTo(once));
    }

    [Test]
    public void AForgottenSlotEarnsNothing()
    {
        var damagedBy = Scoring.WithDamageFrom(Scoring.WithDamageFrom(0, 2), 5);
        damagedBy = Scoring.Without(damagedBy, 2);

        Assert.That(Scoring.IsAssist(damagedBy, 2, killerSlot: 0), Is.False);
        Assert.That(Scoring.IsAssist(damagedBy, 5, killerSlot: 0), Is.True);
    }
}
