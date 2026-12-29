using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Simulation;

public class FreeIndexTests
{
    private const int Count = 11;

    [Test]
    public void EachIndexIsGivenOnceUntilAllAreTaken()
    {
        var random = new SeededRandom(7);
        var taken = 0u;
        for (var i = 0; i < Count; i++)
        {
            var index = FreeIndex.Pick(taken, Count, random);
            Assert.That(taken & (1u << index), Is.Zero, "index " + index + " given twice");
            taken |= 1u << index;
        }

        for (var i = 0; i < 100; i++)
        {
            Assert.That(FreeIndex.Pick(taken, Count, random), Is.InRange(0, Count - 1), "all taken: any one");
        }
    }

    [Test]
    public void TheLastFreeIndexIsTheOnePicked()
    {
        var free = Count / 2;
        var taken = ((1u << Count) - 1) & ~(1u << free);

        Assert.That(FreeIndex.Pick(taken, Count, new SeededRandom(3)), Is.EqualTo(free));
    }

    [Test]
    public void FreeIndicesAreAllReachable()
    {
        var random = new SeededRandom(11);
        var seen = 0u;
        for (var i = 0; i < 1000; i++)
        {
            seen |= 1u << FreeIndex.Pick(0u, Count, random);
        }

        Assert.That(seen, Is.EqualTo((1u << Count) - 1));
    }

    [Test]
    public void AFullMaskOfMaxCountStillPicks()
    {
        Assert.That(FreeIndex.Pick(uint.MaxValue, FreeIndex.MaxCount, new SeededRandom(5)),
            Is.InRange(0, FreeIndex.MaxCount - 1));
    }
}
