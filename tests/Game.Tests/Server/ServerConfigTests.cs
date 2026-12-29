using Game.Maps;
using Game.Net.LinkSim;
using Game.Net.Transport;
using Game.Server;

using NUnit.Framework;

namespace Game.Tests.Server;

public class ServerConfigTests
{
    [Test]
    public void DefaultsAreValid()
    {
        var config = new ServerConfig();

        Assert.That(config.WhyInvalid(), Is.Null);
        Assert.That(config.Port, Is.EqualTo(NetworkPort.Default));
        Assert.That(config.Address, Is.EqualTo(NetworkPort.AnyAddress));
        Assert.That(config.Map, Is.EqualTo(MapList.Default));
        Assert.That(config.SimulatedNetwork.IsActive, Is.False);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(65536)]
    public void RefusesPortOutOfRange(int port)
    {
        Assert.That(new ServerConfig { Port = port }.WhyInvalid(), Does.Contain("port"));
    }

    [TestCase("*")]
    [TestCase("192.168.1.64")]
    [TestCase("::1")]
    public void AcceptsAnyOrIpAddress(string address)
    {
        Assert.That(new ServerConfig { Address = address }.WhyInvalid(), Is.Null);
    }

    [TestCase("")]
    [TestCase("localhost")]
    [TestCase("192.168.1.64:27015")]
    public void RefusesBadAddress(string address)
    {
        Assert.That(new ServerConfig { Address = address }.WhyInvalid(), Does.Contain("address"));
    }

    [TestCase("")]
    [TestCase("../Secret")]
    [TestCase("Dev Arena")]
    public void RefusesBadMapName(string map)
    {
        Assert.That(new ServerConfig { Map = map }.WhyInvalid(), Does.Contain("map"));
    }

    [Test]
    public void RefusesBadSimulatedNetwork()
    {
        var config = new ServerConfig { SimulatedNetwork = new SimulatedNetwork(100, 0, 150f) };

        Assert.That(config.WhyInvalid(), Does.Contain("loss"));
    }
}
