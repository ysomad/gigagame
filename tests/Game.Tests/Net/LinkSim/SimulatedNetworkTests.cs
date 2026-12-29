using Game.Net.LinkSim;

using NUnit.Framework;

namespace Game.Tests.Net.LinkSim;

public class SimulatedNetworkTests
{
    [Test]
    public void NoneIsInactiveAndValid()
    {
        var network = new SimulatedNetwork();

        Assert.That(network.IsActive, Is.False);
        Assert.That(network.WhyInvalid(), Is.Null);
    }

    [Test]
    public void PingIsSplitBetweenDirections()
    {
        var network = new SimulatedNetwork(100, 10, 2f);

        Assert.That(network.IsActive, Is.True);
        Assert.That(network.Link.OneWayLatencySeconds, Is.EqualTo(0.05).Within(1e-9));
        Assert.That(network.Link.JitterSeconds, Is.EqualTo(0.01).Within(1e-9));
        Assert.That(network.Link.LossRate, Is.EqualTo(0.02f).Within(1e-6f));
    }

    [TestCase(-1, 0, 0f, "ping")]
    [TestCase(0, -1, 0f, "jitter")]
    [TestCase(0, 0, -0.5f, "loss")]
    [TestCase(0, 0, 100.5f, "loss")]
    [TestCase(0, 0, float.NaN, "loss")]
    public void RefusesNegativeOrImpossible(int ping, int jitter, float loss, string reason)
    {
        Assert.That(new SimulatedNetwork(ping, jitter, loss).WhyInvalid(), Does.Contain(reason));
    }
}
