using Game.Simulation;

using NUnit.Framework;

namespace Game.Tests.Simulation;

public class TickBufferTests
{
    [Test]
    public void ReturnsStoredValue()
    {
        var buffer = new TickBuffer<int>(8);
        buffer.Set(5, 42);

        Assert.That(buffer.TryGet(5, out var value), Is.True);
        Assert.That(value, Is.EqualTo(42));
    }

    [Test]
    public void OverwrittenTickIsGone()
    {
        var buffer = new TickBuffer<int>(8);
        buffer.Set(5, 1);
        buffer.Set(5 + buffer.Capacity, 2);

        Assert.That(buffer.TryGet(5, out _), Is.False);
        Assert.That(buffer.TryGet(5 + buffer.Capacity, out var value), Is.True);
        Assert.That(value, Is.EqualTo(2));
    }

    [Test]
    public void ClearForgetsEverything()
    {
        var buffer = new TickBuffer<int>(8);
        buffer.Set(1, 1);
        buffer.Clear();

        Assert.That(buffer.TryGet(1, out _), Is.False);
    }
}
