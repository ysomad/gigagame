using Game.UI;

using NUnit.Framework;

namespace Game.Tests.UI;

public class TextsTests
{
    [Test]
    public void RatiosShowOneDecimal()
    {
        Assert.That(Texts.Ratio(2.5f), Is.EqualTo("2.5"));
        Assert.That(Texts.Ratio(3f), Is.EqualTo("3.0"));
        Assert.That(Texts.Ratio(1f / 3f), Is.EqualTo("0.3"));
    }
}
