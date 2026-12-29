using Game.Combat;
using Game.Combat.Scores;

using NUnit.Framework;

namespace Game.Tests.Combat.Scores;

public class ScoreRatiosTests
{
    [Test]
    public void KillDeathDividesByDeathsAndNoDeathsCountsAsOne()
    {
        Assert.That(ScoreRatios.KillDeath(5, 2), Is.EqualTo(2.5f));
        Assert.That(ScoreRatios.KillDeath(3, 0), Is.EqualTo(3f));
    }

    [Test]
    public void MoreKillsRankFirstWhateverTheRatio()
    {
        var leader = new ScoreRow(1, 25, 10, 0, 0);
        var camper = new ScoreRow(2, 3, 0, 0, 0);

        Assert.That(ScoreRatios.Compare(leader, camper), Is.Negative);
        Assert.That(ScoreRatios.Compare(camper, leader), Is.Positive);
    }

    [Test]
    public void EqualKillsRankFewerDeathsThenMoreAssistsThenLowerId()
    {
        Assert.That(ScoreRatios.Compare(new ScoreRow(9, 5, 1, 0, 0), new ScoreRow(1, 5, 2, 9, 0)), Is.Negative);
        Assert.That(ScoreRatios.Compare(new ScoreRow(9, 5, 2, 3, 0), new ScoreRow(1, 5, 2, 1, 0)), Is.Negative);
        Assert.That(ScoreRatios.Compare(new ScoreRow(1, 5, 2, 1, 0), new ScoreRow(2, 5, 2, 1, 0)), Is.Negative);
        Assert.That(ScoreRatios.Compare(new ScoreRow(1, 0, 0, 0, 0), new ScoreRow(1, 0, 0, 0, 0)), Is.Zero);
    }
}
