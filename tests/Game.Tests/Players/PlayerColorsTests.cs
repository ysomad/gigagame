using Game.Players;
using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Players;

public class PlayerColorsTests
{
    private const float MinSaturation = 0.5f;

    /// <summary>A full match must not run out: every player gets a color nobody else has.</summary>
    [Test]
    public void ColorsCoverAFullMatchAndFitTheWire()
    {
        Assert.That(PlayerColors.Count, Is.InRange(MatchLimits.MaxPlayers, PlayerColors.MaxColors));
    }

    /// <summary>The kill feed marks the own player white, so no player's color may be white or near it.</summary>
    [Test]
    public void NoPlayerIsWhite()
    {
        foreach (var color in PlayerColors.Colors)
        {
            Assert.That(color.S, Is.GreaterThanOrEqualTo(MinSaturation), color.ToString());
        }
    }

    [Test]
    public void NoTwoColorsAreTheSame()
    {
        var colors = PlayerColors.Colors;
        for (var i = 0; i < colors.Length; i++)
        {
            for (var j = i + 1; j < colors.Length; j++)
            {
                Assert.That(colors[i], Is.Not.EqualTo(colors[j]), "colors " + i + " and " + j);
            }
        }
    }
}
