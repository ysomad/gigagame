using Game.Net.LinkSim;
using Game.Net.Transport;

using System;

using NUnit.Framework;

namespace Game.Tests;

public class LaunchOptionsTests
{
    [Test]
    public void ServerTakesOnlyItsConfigPath()
    {
        var options = LaunchOptions.Parse(new[] { "--server", "--config", "/srv/arena.cfg" }, false, false);

        Assert.That(options.IsServer, Is.True);
        Assert.That(options.ConfigPath, Is.EqualTo("/srv/arena.cfg"));
    }

    [TestCase("--port", "27016")]
    [TestCase("--sim-ping", "100")]
    [TestCase("--connect", "127.0.0.1")]
    public void ServerRefusesClientOptions(string option, string value)
    {
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(new[] { "--server", option, value }, false, false));
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(new[] { option, value }, true, false));
    }

    [Test]
    public void MapIsNoLongerAnOption()
    {
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(new[] { "--map", "Boxyard" }, false, false));
    }

    [Test]
    public void ClientTakesPortAndSimulatedNetwork()
    {
        var options = LaunchOptions.Parse(
            new[] { "--connect", "10.0.0.2", "--port", "27016", "--sim-ping", "100", "--sim-loss", "2" },
            false, false);

        Assert.That(options.Host, Is.EqualTo("10.0.0.2"));
        Assert.That(options.Port, Is.EqualTo(27016));
        Assert.That(options.SimulatedNetwork, Is.EqualTo(new SimulatedNetwork(100, 0, 2f)));
    }

    [Test]
    public void EditorRunsUseTheDevelopmentPortAndExportsTheHostedOneUnlessGiven()
    {
        Assert.That(LaunchOptions.Parse(Array.Empty<string>(), false, true).Port, Is.EqualTo(NetworkPort.Development));
        Assert.That(LaunchOptions.Parse(Array.Empty<string>(), false, false).Port, Is.EqualTo(NetworkPort.Default));
        Assert.That(LaunchOptions.Parse(new[] { "--port", "5000" }, false, true).Port, Is.EqualTo(5000));
    }

    [Test]
    public void IconBakeStartsNoLocalServer()
    {
        var options = LaunchOptions.Parse(new[] { "--bake-weapon-icons" }, false, true);

        Assert.That(options.IsWeaponIconBake, Is.True);
        Assert.That(options.StartsLocalServer, Is.False);
    }

    [TestCase("--physics-check")]
    [TestCase("--pose-check")]
    [TestCase("--weapon-setup-check")]
    [TestCase("--map-check")]
    [TestCase("--bake-weapon-icons")]
    public void ToolsRunOnlyWithTheEditorBinary(string option)
    {
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(new[] { option }, false, false));
        Assert.That(LaunchOptions.Parse(new[] { option }, false, true).StartsLocalServer, Is.False);
    }
}
