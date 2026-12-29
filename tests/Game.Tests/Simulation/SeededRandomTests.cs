using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Simulation;

public class SeededRandomTests
{
    [Test]
    public void SameSeedGivesSameSequence()
    {
        var a = new SeededRandom(123);
        var b = new SeededRandom(123);
        for (var i = 0; i < 100; i++)
        {
            Assert.That(a.NextInt(0, 1000), Is.EqualTo(b.NextInt(0, 1000)));
        }
    }

    [Test]
    public void ValuesStayInRange()
    {
        var random = new SeededRandom(0);
        for (var i = 0; i < 10000; i++)
        {
            Assert.That(random.NextFloat(), Is.InRange(0f, 0.99999994f));
            Assert.That(random.NextInt(-3, 4), Is.InRange(-3, 3));
        }
    }
}
