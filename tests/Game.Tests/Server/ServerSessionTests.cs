using System;

using Game.Audio;
using Game.Combat.Scores;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Net.Messages;
using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Physics;
using Game.Players;
using Game.Server;
using Game.Simulation;
using Game.Tests.Fakes;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Server;

/// <summary>Drives the server with hand-written packets from a raw client endpoint.</summary>
public class ServerSessionTests
{
    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);

    private readonly byte[] _buffer = new byte[PacketLimits.MaxPacketBytes];
    private readonly AnalyticPhysicsWorld _world = TestMaps.Floor();
    private MemoryTransport _serverTransport = null!;
    private ServerSession _server = null!;

    [SetUp]
    public void SetUp()
    {
        _serverTransport = new MemoryTransport();
        _server = new ServerSession(
            _serverTransport, new ManualTimeSource(), _world, TestMaps.ArenaName, MatchHarness.MatchSeed,
            TestMaps.ArenaSpawns());
    }

    [Test]
    public void FirstEntityIdFollowsTheSeedAndIsNeverZero()
    {
        Assert.That(ServerSession.FirstEntityId(0), Is.EqualTo(1));
        Assert.That(ServerSession.FirstEntityId(41), Is.EqualTo(42));
        Assert.That(ServerSession.FirstEntityId(MatchLimits.MaxEntityId), Is.EqualTo(1));
        Assert.That(ServerSession.FirstEntityId(uint.MaxValue), Is.InRange(1, MatchLimits.MaxEntityId));
    }

    [Test]
    public void HelloGetsWelcomeAndSpawnsPlayer()
    {
        Join(out var entityId);

        Assert.That(_server.PlayerCount, Is.EqualTo(1));
        Assert.That(_server.TryGetPlayer(entityId, out _), Is.True);
    }

    [TestCase(1, 0u, TestName = "WrongVersionIsRejectedAndDisconnected")]
    [TestCase(0, 1u, TestName = "OtherTuningIsRejectedAsAnotherVersion")]
    public void MismatchIsRejectedAsAnotherVersion(int versionOffset, uint tuningOffset)
    {
        var client = Connect();
        SendHello(client, ProtocolVersion.Current + versionOffset, Tuning.Hash() + tuningOffset);
        _server.Tick();

        Assert.That(ReadMessage(client, out var reader), Is.EqualTo(MessageType.Rejected));
        RejectedMessage.TryRead(ref reader, out var reason);
        Assert.That(reason, Is.EqualTo(RejectReason.VersionMismatch));
        Assert.That(_server.PlayerCount, Is.Zero);
    }

    [Test]
    public void FullServerRejects()
    {
        for (var i = 0; i < MatchLimits.MaxPlayers; i++)
        {
            Join(out _);
        }

        var extra = Connect();
        SendHello(extra, ProtocolVersion.Current, Tuning.Hash());
        _server.Tick();

        Assert.That(ReadMessage(extra, out var reader), Is.EqualTo(MessageType.Rejected));
        RejectedMessage.TryRead(ref reader, out var reason);
        Assert.That(reason, Is.EqualTo(RejectReason.ServerFull));
    }

    [Test]
    public void MissingInputRepeatsTheLastOne()
    {
        var client = Join(out var entityId);
        SendInputs(client, new PlayerInput(_server.CurrentTick + 1, PlayerInput.AxisMax, 0, 0));
        _server.Tick();
        _server.TryGetPlayer(entityId, out var afterInput);
        _server.Tick();
        _server.TryGetPlayer(entityId, out var afterRepeat);

        Assert.That(afterInput.Velocity.Z, Is.LessThan(0f));
        Assert.That(afterRepeat.Velocity.Z, Is.LessThan(afterInput.Velocity.Z));
    }

    [Test]
    public void DuplicateInputIsAppliedOnce()
    {
        var client = Join(out var entityId);
        _server.TryGetPlayer(entityId, out var expected);
        var input = new PlayerInput(_server.CurrentTick + 1, PlayerInput.AxisMax, 0, 0);
        SendInputs(client, input);
        SendInputs(client, input);
        _server.Tick();
        _server.TryGetPlayer(entityId, out var player);

        PlayerSimulation.Step(ref expected, input, new CollisionScene(_world, default, expected.EntityId));
        Assert.That(player, Is.EqualTo(expected));
    }

    [Test]
    public void InputsPastThePacketBudgetAreDropped()
    {
        var client = Join(out var entityId);
        var tick = _server.CurrentTick + 1;
        for (var i = 0; i < InputRules.MaxInputPacketsPerTick; i++)
        {
            SendInputs(client, new PlayerInput(tick + 1 + i, 0, 0, 0));
        }

        SendInputs(client, new PlayerInput(tick, PlayerInput.AxisMax, 0, 0));
        _server.Tick();
        _server.TryGetPlayer(entityId, out var player);

        Assert.That(player.Velocity.Z, Is.Zero, "the forward input past the budget moved the player");
    }

    [Test]
    public void CheatingClientCannotOutrunTheSpeedCap()
    {
        var client = Join(out var entityId);
        for (var i = 0; i < SimulationRate.TicksPerSecond * 2; i++)
        {
            var tick = _server.CurrentTick + 1;
            SendInputs(client, new PlayerInput(tick + InputRules.MaxInputLeadTicks + 50, sbyte.MinValue, 0, 0));
            SendInputs(client, new PlayerInput(tick, sbyte.MinValue, sbyte.MinValue, 0));
            _server.Tick();
        }

        _server.TryGetPlayer(entityId, out var player);
        var horizontal = new Vector2(player.Velocity.X, player.Velocity.Z);
        Assert.That(horizontal.Length(), Is.LessThanOrEqualTo(MovementSettings.WalkSpeed + 0.01f));
    }

    [Test]
    public void CheatingClientCannotFireFasterThanThePistol()
    {
        var client = Join(out var entityId);
        var ticks = Pistol.ShotTicks * 4;
        for (var i = 0; i < ticks; i++)
        {
            // A new press every other tick, and claims of a full magazine are not even possible.
            var buttons = i % 2 == 0 ? InputButtons.Fire : InputButtons.None;
            SendInputs(client, new PlayerInput(_server.CurrentTick + 1, 0, 0, 0, 0, buttons));
            _server.Tick();
        }

        _server.TryGetPlayer(entityId, out var player);
        Assert.That(Pistol.Magazine - player.Ammo, Is.EqualTo(4));
    }

    [Test]
    public void JoinersGetNamesAndSpawnApart()
    {
        Join(out var first);
        Join(out var second);

        _server.TryGetPlayer(first, out var a);
        _server.TryGetPlayer(second, out var b);
        Assert.That(_server.GetPlayerName(second), Is.EqualTo("tester"));
        Assert.That(a.IsAlive && b.IsAlive, Is.True);
        Assert.That(a.Health, Is.EqualTo(WeaponSettings.MaxHealth));
        Assert.That(a.Position.DistanceTo(b.Position), Is.GreaterThan(1f), "never on the first one's spawn");
    }

    [Test]
    public void EveryoneGetsTheirOwnDeathVoiceAndColorAndALeaverFreesThem()
    {
        var clients = new MemoryTransport[MatchLimits.MaxPlayers];
        var ids = new int[MatchLimits.MaxPlayers];
        for (var i = 0; i < clients.Length; i++)
        {
            clients[i] = Join(out ids[i]);
        }

        AssertDistinctVoicesAndColors(ids);

        clients[3].Disconnect(1);
        _server.Tick();
        Join(out ids[3]);

        AssertDistinctVoicesAndColors(ids);
    }

    [Test]
    public void SnapshotsGoOutEverySnapshotTickWithSlack()
    {
        var client = Join(out _);
        var lead = 5;
        var snapshots = 0;
        var lastSlack = 0;
        for (var i = 0; i < SimulationRate.TicksPerSecond; i++)
        {
            SendInputs(client, new PlayerInput(_server.CurrentTick + lead, 0, 0, 0));
            _server.Tick();
            while (client.TryReceive(_buffer, out var packet))
            {
                var reader = new BitReader(_buffer.AsSpan(0, packet.Length));
                MessageHeader.TryRead(ref reader, out var type);
                if (type == MessageType.Snapshot)
                {
                    var players = new PlayerState[MatchLimits.MaxPlayers];
                    SnapshotMessage.TryRead(ref reader, new PlayerRoster(), out _, out lastSlack, out _, players, out _,
                        out _);
                    snapshots++;
                }
            }
        }

        Assert.That(snapshots, Is.EqualTo(SimulationRate.SnapshotsPerSecond));
        Assert.That(lastSlack, Is.EqualTo(lead - 1));
    }

    [Test]
    public void DisconnectFreesTheSlot()
    {
        var client = Join(out _);
        client.Disconnect(1);
        _server.Tick();

        Assert.That(_server.PlayerCount, Is.Zero);
    }

    [Test]
    public void EveryoneGetsTheScoreboardWhenSomeoneJoinsOrLeaves()
    {
        var first = Join(out var firstId);
        var second = Join(out var secondId);
        var rows = new ScoreRow[MatchLimits.MaxPlayers];

        Assert.That(NewestScoreboard(first, rows), Is.EqualTo(2), "the first hears of the newcomer");
        Assert.That(rows[0], Is.EqualTo(new ScoreRow(firstId, 0, 0, 0, 0)));
        Assert.That(rows[1], Is.EqualTo(new ScoreRow(secondId, 0, 0, 0, 0)));

        second.Disconnect(1);
        _server.Tick();

        Assert.That(NewestScoreboard(first, rows), Is.EqualTo(1), "the leaver is gone");
        Assert.That(rows[0].EntityId, Is.EqualTo(firstId));
    }

    [Test]
    public void NothingIsResentWhileScoresAndPingsStandStill()
    {
        var client = Join(out _);
        for (var i = 0; i < SimulationRate.TicksPerSecond * 5; i++)
        {
            _server.Tick();
        }

        Assert.That(NewestScoreboard(client, new ScoreRow[MatchLimits.MaxPlayers]), Is.EqualTo(-1));
    }

    private void AssertDistinctVoicesAndColors(int[] entityIds)
    {
        var seenVoices = 0u;
        var seenColors = 0u;
        foreach (var entityId in entityIds)
        {
            var voice = _server.GetDeathVoice(entityId);
            Assert.That(voice, Is.InRange(0, DeathVoices.Count - 1));
            Assert.That(seenVoices & (1u << voice), Is.Zero, "voice " + voice + " given twice");
            seenVoices |= 1u << voice;
            var color = _server.GetColor(entityId);
            Assert.That(color, Is.InRange(0, PlayerColors.Count - 1));
            Assert.That(seenColors & (1u << color), Is.Zero, "color " + color + " given twice");
            seenColors |= 1u << color;
        }
    }

    /// <summary>Rows of the newest scoreboard waiting for <paramref name="client"/>, or -1 if none came.</summary>
    private int NewestScoreboard(MemoryTransport client, ScoreRow[] rows)
    {
        var count = -1;
        while (client.TryReceive(_buffer, out var packet))
        {
            var reader = new BitReader(_buffer.AsSpan(0, packet.Length));
            if (packet.Kind == TransportEventKind.Data
                && MessageHeader.TryRead(ref reader, out var type)
                && type == MessageType.Scoreboard)
            {
                Assert.That(ScoreboardMessage.TryRead(ref reader, rows, out count), Is.True);
            }
        }

        return count;
    }

    private MemoryTransport Connect()
    {
        var client = new MemoryTransport();
        MemoryTransport.Link(_serverTransport, client);
        client.TryReceive(_buffer, out _);
        return client;
    }

    private MemoryTransport Join(out int entityId)
    {
        var client = Connect();
        SendHello(client, ProtocolVersion.Current, Tuning.Hash());
        _server.Tick();
        Assert.That(ReadMessage(client, out var reader), Is.EqualTo(MessageType.Welcome));
        WelcomeMessage.TryRead(ref reader, out entityId, out _, out _, out _);
        while (client.TryReceive(_buffer, out _))
        {
        }

        return client;
    }

    private void SendHello(MemoryTransport client, int version, uint tuningHash)
    {
        var writer = new BitWriter(_buffer);
        HelloMessage.Write(ref writer, version, tuningHash, "tester", BodyId.Male);
        client.Send(1, Channel.Reliable, _buffer.AsSpan(0, writer.BytesWritten));
    }

    private void SendInputs(MemoryTransport client, params PlayerInput[] newestFirst)
    {
        var writer = new BitWriter(_buffer);
        InputMessage.Write(ref writer, newestFirst, long.MinValue, double.NaN);
        client.Send(1, Channel.Unreliable, _buffer.AsSpan(0, writer.BytesWritten));
    }

    private MessageType ReadMessage(MemoryTransport client, out BitReader reader)
    {
        do
        {
            Assert.That(client.TryReceive(_buffer, out var packet), Is.True, "no message");
            if (packet.Kind != TransportEventKind.Data)
            {
                continue;
            }

            reader = new BitReader(_buffer.AsSpan(0, packet.Length));
            MessageHeader.TryRead(ref reader, out var type);
            return type;
        }
        while (true);
    }
}
