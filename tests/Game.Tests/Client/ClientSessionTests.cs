using Game.Client;
using Game.Net.LinkSim;
using Game.Net.Messages;
using Game.Server;
using Game.Simulation;
using Game.Tests.Fakes;

using NUnit.Framework;

namespace Game.Tests.Client;

public class ClientSessionTests
{
    [Test]
    public void JoinsAndLearnsItsEntity()
    {
        var match = new MatchHarness(1, null);
        match.RunSeconds(0.1);

        var client = match.Client(0);
        Assert.That(client.State, Is.EqualTo(ClientState.Playing));
        Assert.That(match.Server.TryGetPlayer(client.OwnEntityId, out _), Is.True);
        Assert.That(client.OwnEntityId, Is.EqualTo(ServerSession.FirstEntityId(MatchHarness.MatchSeed)));
        Assert.That(client.MatchSeed, Is.EqualTo(MatchHarness.MatchSeed));
        Assert.That(client.MapName, Is.EqualTo(TestMaps.ArenaName));
    }

    [Test]
    public void WelcomeWaitsForTheMapBeforePlaying()
    {
        var server = new MemoryTransport();
        var transport = new MemoryTransport();
        MemoryTransport.Link(server, transport);
        var session = new ServerSession(
            server, new ManualTimeSource(), TestMaps.Arena(), TestMaps.ArenaName, MatchHarness.MatchSeed,
            TestMaps.ArenaSpawns());
        var client = new ClientSession(transport, new ManualTimeSource(), TestMaps.Arena(), "loader");

        for (var i = 0; i < 4; i++)
        {
            session.Tick();
            client.Update(SimulationRate.TickDt, default);
        }

        Assert.That(client.State, Is.EqualTo(ClientState.Loading));
        Assert.That(client.MapName, Is.EqualTo(TestMaps.ArenaName));
        var tickWhileLoading = client.CurrentTick;
        client.Update(SimulationRate.TickDt * 10, default);
        Assert.That(client.CurrentTick, Is.EqualTo(tickWhileLoading + 10), "the clock runs while loading");
        client.StartPlaying();
        Assert.That(client.State, Is.EqualTo(ClientState.Playing));
    }

    [Test]
    public void GivesUpOnAServerThatNeverWelcomes()
    {
        var transport = new MemoryTransport();
        MemoryTransport.Link(new MemoryTransport(), transport);
        var time = new ManualTimeSource();
        var client = new ClientSession(transport, time, TestMaps.Arena(), "waiting");

        time.NowSeconds = ClientSession.ConnectTimeoutSeconds - 0.1;
        client.Update(SimulationRate.TickDt, default);
        Assert.That(client.State, Is.EqualTo(ClientState.Connecting));

        time.NowSeconds = ClientSession.ConnectTimeoutSeconds + 0.1;
        client.Update(SimulationRate.TickDt, default);
        Assert.That(client.State, Is.EqualTo(ClientState.Disconnected));
        Assert.That(client.TimedOut, Is.True);
    }

    [Test]
    public void JoinsOverABadNetworkWithoutTimingOut()
    {
        var match = new MatchHarness(1, LinkConditions.FromPing(100, 0, 2));
        match.RunSeconds(3);

        Assert.That(match.Client(0).State, Is.EqualTo(ClientState.Playing));
        Assert.That(match.Client(0).TimedOut, Is.False);
    }

    [Test]
    public void PerfectNetworkNeedsNoCorrectionsAfterJoining()
    {
        var match = new MatchHarness(1, null);
        match.RunSeconds(1);
        var afterJoin = match.Client(0).Corrections;

        match.SetInput(0, 127, 40, 3000);
        match.RunSeconds(5);

        Assert.That(match.Client(0).Corrections, Is.EqualTo(afterJoin));
    }

    [Test]
    public void ClientRunsAheadByTheTargetSlack()
    {
        var match = new MatchHarness(1, LinkConditions.FromPing(100, 0, 0));
        match.RunSeconds(3);

        var slack = match.Client(0).LastInputSlack;
        Assert.That(slack, Is.InRange(
            ClockSync.TargetSlackTicks - ClockSync.SlackToleranceTicks,
            ClockSync.TargetSlackTicks + ClockSync.SlackToleranceTicks));
    }

    [Test]
    public void ServerDisagreementIsCorrected()
    {
        var match = new MatchHarness(1, null);
        match.RunSeconds(1);
        var client = match.Client(0);
        match.SetInput(0, 127, 0, 0);
        match.RunSeconds(0.5);
        var before = client.Corrections;

        // The server stops hearing the client and keeps repeating "forward" while the client stops.
        match.Switches[0].DropOutgoing = true;
        match.SetInput(0, 0, 0, 0);
        match.RunSeconds(0.25);
        match.Switches[0].DropOutgoing = false;
        match.RunSeconds(1);

        match.Server.TryGetPlayer(client.OwnEntityId, out var server);
        Assert.That(client.Corrections, Is.GreaterThan(before));
        Assert.That(client.PredictedState.WithoutPose(), Is.EqualTo(server.WithoutPose()));
    }

    [Test]
    public void ExtraClientIsRejectedWhenServerIsFull()
    {
        var match = new MatchHarness(MatchLimitsPlusOne(), null);
        match.RunSeconds(0.1);

        Assert.That(match.Client(MatchLimitsPlusOne() - 1).State, Is.EqualTo(ClientState.Rejected));
        Assert.That(match.Client(MatchLimitsPlusOne() - 1).RejectReason, Is.EqualTo(RejectReason.ServerFull));
    }

    private static int MatchLimitsPlusOne() => Game.Simulation.MatchLimits.MaxPlayers + 1;
}
