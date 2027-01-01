using System;

using Game.Audio;
using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Pickups;
using Game.Combat.Projectiles;
using Game.Combat.Scores;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Net.Messages;
using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Players;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Simulation.Poses;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Net.Messages;

public class MessageRoundTripTests
{
    [TestCase(CombatEventKind.Hit, Channel.Reliable)]
    [TestCase(CombatEventKind.Killed, Channel.Reliable)]
    [TestCase(CombatEventKind.Spawned, Channel.Reliable)]
    [TestCase(CombatEventKind.Attacked, Channel.Unreliable)]
    public void OnlyAttackedEventsMayBeLost(CombatEventKind kind, Channel expected)
    {
        Assert.That(CombatEventMessage.ChannelFor(kind), Is.EqualTo(expected));
    }

    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);
    private const long SnapshotTick = 5000;

    private readonly byte[] _buffer = new byte[PacketLimits.MaxPacketBytes];

    [Test]
    public void ProtocolVersionIsPinned()
    {
        // Changing any layout below must bump ProtocolVersion.Current and update this pin.
        Assert.That(ProtocolVersion.Current, Is.EqualTo(31));
    }

    [Test]
    public void Hello()
    {
        var writer = new BitWriter(_buffer);
        HelloMessage.Write(ref writer, ProtocolVersion.Current, 0xDEADBEEF, "Zed_9", BodyId.Female);

        var reader = Read(writer, MessageType.Hello);
        Assert.That(HelloMessage.TryReadVersion(ref reader, out var version), Is.True);
        Assert.That(version, Is.EqualTo(ProtocolVersion.Current));
        Assert.That(HelloMessage.TryReadRest(ref reader, out var tuningHash, out var name, out var body), Is.True);
        Assert.That(tuningHash, Is.EqualTo(0xDEADBEEF));
        Assert.That(name, Is.EqualTo("Zed_9"));
        Assert.That(body, Is.EqualTo(BodyId.Female));
    }

    [Test]
    public void HelloVersionKeepsItsPlaceForEveryVersion()
    {
        // An old server reads only the version: it must sit right after the header, 16 bits.
        var writer = new BitWriter(_buffer);
        HelloMessage.Write(ref writer, 0xABCD, 0, "x", BodyId.Male);

        var reader = Read(writer, MessageType.Hello);
        Assert.That(reader.ReadBits(ProtocolVersion.Bits), Is.EqualTo(0xABCD));
    }

    [TestCase("  Al ice!😀  ", "Al ice")]
    [TestCase("", PlayerName.Fallback)]
    [TestCase("ÄÖÜ", PlayerName.Fallback)]
    [TestCase("abcdefghijklmnopqrstuvwxyz", "abcdefghijklmnop")]
    public void NamesAreCleanedToWhatEveryFontHas(string raw, string expected)
    {
        Assert.That(PlayerName.Sanitize(raw), Is.EqualTo(expected));
    }

    [Test]
    public void Welcome()
    {
        var writer = new BitWriter(_buffer);
        WelcomeMessage.Write(ref writer, 42, 1234567, 0xDEADBEEF, "Boxyard");

        var reader = Read(writer, MessageType.Welcome);
        Assert.That(
            WelcomeMessage.TryRead(ref reader, out var entityId, out var tick, out var seed, out var map),
            Is.True);
        Assert.That(entityId, Is.EqualTo(42));
        Assert.That(tick, Is.EqualTo(1234567));
        Assert.That(seed, Is.EqualTo(0xDEADBEEF));
        Assert.That(map, Is.EqualTo("Boxyard"));
    }

    [TestCase("")]
    [TestCase("../Main")]
    [TestCase("Dev Arena")]
    public void WelcomeWithABadMapNameIsRejected(string mapName)
    {
        var writer = new BitWriter(_buffer);
        WelcomeMessage.Write(ref writer, 1, 2, 3, mapName);

        var reader = Read(writer, MessageType.Welcome);
        Assert.That(WelcomeMessage.TryRead(ref reader, out _, out _, out _, out _), Is.False);
    }

    [Test]
    public void Rejected()
    {
        var writer = new BitWriter(_buffer);
        RejectedMessage.Write(ref writer, RejectReason.ServerFull);

        var reader = Read(writer, MessageType.Rejected);
        Assert.That(RejectedMessage.TryRead(ref reader, out var reason), Is.True);
        Assert.That(reason, Is.EqualTo(RejectReason.ServerFull));
    }

    [Test]
    public void Input()
    {
        var inputs = new[]
        {
            new PlayerInput(100, 127, -128, 65535, PitchAngle.Max, InputButtons.All, ushort.MaxValue),
            new PlayerInput(
                99, -5, 3, 0, -PitchAngle.MaxDown, InputButtons.Fire | InputButtons.Crouch | InputButtons.Slide, 5000),
            new PlayerInput(98, 0, 0, 1234, -77, InputButtons.Jump),
        };
        var writer = new BitWriter(_buffer);
        InputMessage.Write(ref writer, inputs, 90, 0.0125);

        var reader = Read(writer, MessageType.Input);
        var read = new PlayerInput[InputMessage.MaxInputs];
        Assert.That(InputMessage.TryRead(ref reader, read, out var count, out var snapshotTick, out var held), Is.True);
        Assert.That(count, Is.EqualTo(inputs.Length));
        Assert.That(snapshotTick, Is.EqualTo(90));
        Assert.That(held, Is.EqualTo(0.0125).Within(1e-9));
        for (var i = 0; i < count; i++)
        {
            Assert.That(read[i].Tick, Is.EqualTo(inputs[i].Tick));
            Assert.That(read[i].Forward, Is.EqualTo(inputs[i].Forward));
            Assert.That(read[i].Right, Is.EqualTo(inputs[i].Right));
            Assert.That(read[i].Yaw, Is.EqualTo(inputs[i].Yaw));
            Assert.That(read[i].Pitch, Is.EqualTo(inputs[i].Pitch));
            Assert.That(read[i].Buttons, Is.EqualTo(inputs[i].Buttons));
            Assert.That(read[i].ViewDelay, Is.EqualTo(inputs[i].ViewDelay));
        }
    }

    [Test]
    public void InputWithoutSnapshotSaysSo()
    {
        var writer = new BitWriter(_buffer);
        InputMessage.Write(ref writer, One(new PlayerInput(10, 0, 0, 0)), long.MinValue, double.NaN);

        var reader = Read(writer, MessageType.Input);
        InputMessage.TryRead(
            ref reader, new PlayerInput[InputMessage.MaxInputs], out _, out var snapshotTick, out var held);
        Assert.That(snapshotTick, Is.EqualTo(long.MinValue));
        Assert.That(held, Is.NaN);
    }

    [TestCase(0.0, 0.0)]
    [TestCase(0.0071, 0.007)]
    [TestCase(-0.001, 0.0)]
    [TestCase(HoldTime.MaxSeconds, HoldTime.MaxSeconds)]
    public void HoldTimeRoundsToItsUnit(double seconds, double expected)
    {
        var writer = new BitWriter(_buffer);
        HoldTime.Write(ref writer, seconds);

        var reader = new BitReader(_buffer.AsSpan(0, writer.BytesWritten));
        Assert.That(HoldTime.Read(ref reader), Is.EqualTo(expected).Within(1e-9));
    }

    [TestCase(double.NaN)]
    [TestCase(HoldTime.MaxSeconds + HoldTime.UnitSeconds)]
    public void HoldTimeUnknownOrTooLongReadsAsUnknown(double seconds)
    {
        var writer = new BitWriter(_buffer);
        HoldTime.Write(ref writer, seconds);

        var reader = new BitReader(_buffer.AsSpan(0, writer.BytesWritten));
        Assert.That(HoldTime.Read(ref reader), Is.NaN);
    }

    [Test]
    public void SnapshotCarriesTheOwnersWholeStateExactly()
    {
        var owner = FullState(9);
        var read = RoundTripSnapshot(owner, ownerEntityId: 9);

        Assert.That(read, Is.EqualTo(owner));
    }

    [Test]
    public void SnapshotGivesOthersOnlyWhatDrawsThem()
    {
        var other = FullState(9);
        var read = RoundTripSnapshot(other, ownerEntityId: 1);

        var expected = new PlayerState
        {
            EntityId = other.EntityId,
            Body = other.Body,
            Position = other.Position,
            Yaw = other.Yaw,
            Stance = other.Stance,
            LifeState = other.LifeState,
            SpawnSerial = other.SpawnSerial,
            ReloadEndTick = other.ReloadEndTick,
            Scoped = other.Scoped,
            Pose = other.Pose,
        };
        Assert.That(read, Is.EqualTo(expected));
    }

    [Test]
    public void SnapshotLeavesOutAFinishedBlend()
    {
        var other = FullState(9);
        other.Pose = new PlayerPose { Clip = PoseClip.Run, Phase = 300 };
        var withBlend = FullState(9);

        Assert.That(RoundTripSnapshot(other, ownerEntityId: 1).Pose, Is.EqualTo(other.Pose));
        Assert.That(SnapshotBytes(other), Is.LessThan(SnapshotBytes(withBlend)));
    }

    [Test]
    public void SnapshotTimersThatAreNotSetStayUnset()
    {
        var owner = FullState(3);
        owner.NextAttackTick = 0;
        owner.ReloadEndTick = 0;
        owner.RespawnTick = 0;
        owner.SlideReadyTick = 0;
        owner.SlideEasyUntilTick = 0;
        owner.CrouchOwedUntilTick = 0;
        owner.SkillReadyTick = 0;
        owner.StrikeReadyTick = 0;
        owner.HolsteredSkillReadyTick = 0;

        Assert.That(RoundTripSnapshot(owner, 3), Is.EqualTo(owner));
    }

    [Test]
    public void SnapshotWithAnEmptyHolsterRoundTrips()
    {
        var owner = FullState(3);
        PlayerCombat.Rearm(ref owner);

        Assert.That(RoundTripSnapshot(owner, 3), Is.EqualTo(owner));
    }

    [Test]
    public void SnapshotTimersCoverTheLongestOne()
    {
        int[] timers =
        [
            WeaponSettings.RespawnTicks, Pistol.ReloadTicks, Pistol.ShotTicks,
            MovementSettings.SlideCooldownTicks, MovementSettings.SlideEasyTicks,
            MovementSettings.CrouchCostLimitTicks, MaxSkillCooldownTicks(), MaxDrawTicks(),
        ];
        foreach (var ticks in timers)
        {
            Assert.That(ticks, Is.LessThanOrEqualTo(SnapshotMessage.MaxTimerTicks));
        }
    }

    [Test]
    public void PlayerInfo()
    {
        var writer = new BitWriter(_buffer);
        var sent = new PlayerInfo(77, "Bob", BodyId.Female, DeathVoices.Count - 1, PlayerColors.Count - 1);
        PlayerInfoMessage.Write(ref writer, MatchLimits.MaxPlayers - 1, sent);

        var reader = Read(writer, MessageType.PlayerInfo);
        Assert.That(PlayerInfoMessage.TryRead(ref reader, out var slot, out var read), Is.True);
        Assert.That(slot, Is.EqualTo(MatchLimits.MaxPlayers - 1));
        Assert.That(read, Is.EqualTo(sent));
    }

    [Test]
    public void PlayerInfoWithAnUnknownVoiceIsRefused()
    {
        var writer = new BitWriter(_buffer);
        PlayerInfoMessage.Write(ref writer, 0, new PlayerInfo(77, "Bob", BodyId.Male, DeathVoices.MaxVoices - 1, 0));

        var reader = Read(writer, MessageType.PlayerInfo);
        Assert.That(PlayerInfoMessage.TryRead(ref reader, out _, out _), Is.False);
    }

    [Test]
    public void PlayerInfoWithAnUnknownColorIsRefused()
    {
        var writer = new BitWriter(_buffer);
        PlayerInfoMessage.Write(ref writer, 0, new PlayerInfo(77, "Bob", BodyId.Male, 0, PlayerColors.MaxColors - 1));

        var reader = Read(writer, MessageType.PlayerInfo);
        Assert.That(PlayerInfoMessage.TryRead(ref reader, out _, out _), Is.False);
    }

    [Test]
    public void SnapshotTakesIdAndBodyFromTheRoster()
    {
        var player = FullState(9);
        var writer = new BitWriter(_buffer);
        SnapshotMessage.Write(ref writer, SnapshotTick, -3, 0, One(player), One(4), ownerEntityId: 1);
        var bytes = writer.BytesWritten;

        var roster = new PlayerRoster();
        Assert.That(ReadSnapshotCount(bytes, roster), Is.Zero, "no info yet: left out");

        roster.Set(4, new PlayerInfo(10, "Old", BodyId.Male, 0, 0));
        Assert.That(ReadSnapshotCount(bytes, roster), Is.Zero, "the slot's last player: left out");

        roster.Set(4, new PlayerInfo(9, "Bob", player.Body, 0, 0));
        Assert.That(ReadSnapshotCount(bytes, roster), Is.EqualTo(1));
    }

    [TestCase(0, 0u)]
    [TestCase(1, 1u)]
    [TestCase(5, 0b10110u)]
    [TestCase(PickupRules.MaxPickups, 0xF00F_0FF1u)]
    public void SnapshotCarriesPickupsOnMap(int pickupCount, uint pickupsOnMap)
    {
        var player = FullState(9);
        var writer = new BitWriter(_buffer);
        SnapshotMessage.Write(
            ref writer, SnapshotTick, -3, 0, One(player), One(4), ownerEntityId: 1, pickupsOnMap,
            pickupCount);

        var reader = Read(writer, MessageType.Snapshot);
        var read = new PlayerState[MatchLimits.MaxPlayers];
        var roster = new PlayerRoster();
        roster.Set(4, new PlayerInfo(9, "Bob", player.Body, 0, 0));
        Assert.That(
            SnapshotMessage.TryRead(ref reader, roster, out _, out _, out _, read, out var count, out var pickups),
            Is.True);
        Assert.That(pickups, Is.EqualTo(pickupsOnMap));
        Assert.That(count, Is.EqualTo(1));
    }

    private int ReadSnapshotCount(int bytes, PlayerRoster roster)
    {
        var reader = new BitReader(_buffer.AsSpan(0, bytes));
        MessageHeader.TryRead(ref reader, out _);
        var read = new PlayerState[MatchLimits.MaxPlayers];
        Assert.That(
            SnapshotMessage.TryRead(ref reader, roster, out _, out _, out _, read, out var count, out _), Is.True);
        return count;
    }

    [Test]
    public void Scoreboard()
    {
        var sent = new ScoreRow[MatchLimits.MaxPlayers];
        for (var i = 0; i < sent.Length; i++)
        {
            sent[i] = new ScoreRow(MatchLimits.MaxEntityId - i, i, i * 2, i * 3, i * 40);
        }

        var writer = new BitWriter(_buffer);
        ScoreboardMessage.Write(ref writer, sent);

        var reader = Read(writer, MessageType.Scoreboard);
        var received = new ScoreRow[MatchLimits.MaxPlayers];
        Assert.That(ScoreboardMessage.TryRead(ref reader, received, out var count), Is.True);
        Assert.That(count, Is.EqualTo(sent.Length));
        Assert.That(received, Is.EqualTo(sent));
    }

    [Test]
    public void EmptyScoreboard()
    {
        var writer = new BitWriter(_buffer);
        ScoreboardMessage.Write(ref writer, []);

        var reader = Read(writer, MessageType.Scoreboard);
        var received = new ScoreRow[MatchLimits.MaxPlayers];
        Assert.That(ScoreboardMessage.TryRead(ref reader, received, out var count), Is.True);
        Assert.That(count, Is.Zero);
    }

    [Test]
    public void ScoresAndPingsAboveTheirLimitsAreClamped()
    {
        var writer = new BitWriter(_buffer);
        ScoreboardMessage.Write(ref writer, One(new ScoreRow(5, 5000, -1, 2000, 4000)));

        var reader = Read(writer, MessageType.Scoreboard);
        var received = new ScoreRow[MatchLimits.MaxPlayers];
        Assert.That(ScoreboardMessage.TryRead(ref reader, received, out _), Is.True);
        Assert.That(received[0], Is.EqualTo(new ScoreRow(
            5, ScoreboardMessage.MaxScore, 0, ScoreboardMessage.MaxScore, ScoreboardMessage.MaxPingMilliseconds)));
    }

    [Test]
    public void CombatEvent()
    {
        var position = new Vector3(1.5f, 2f, -3.25f);
        var state = new PlayerState { Position = position };
        StateQuantization.Snap(ref state);
        position = state.Position;
        var sent = new CombatEvent(
            CombatEventKind.Killed, 4, 5, WeaponCatalog.LastId, AttackKind.Blast, 50, BodyPart.Legs, position,
            NoScope: true);
        var writer = new BitWriter(_buffer);
        CombatEventMessage.Write(ref writer, sent);

        var reader = Read(writer, MessageType.CombatEvent);
        Assert.That(CombatEventMessage.TryRead(ref reader, out var received), Is.True);
        Assert.That(received, Is.EqualTo(sent));
    }

    [Test]
    public void ProjectileLaunch()
    {
        var projectile = new Projectile
        {
            Id = 255,
            OwnerEntityId = MatchLimits.MaxEntityId,
            Weapon = WeaponId.RocketLauncher1,
            Origin = StateQuantization.SnapPosition(new Vector3(-12.3f, 1.6f, 30.01f)),
            Yaw = 40000,
            Pitch = (short)-PitchAngle.MaxDown,
            FireTick = SnapshotTick,
            CatchUp = ushort.MaxValue,
        };
        var sent = new ProjectileEvent(ProjectileEventKind.Launched, projectile, projectile.Origin);
        var writer = new BitWriter(_buffer);
        ProjectileMessage.Write(ref writer, sent);

        var reader = Read(writer, MessageType.Projectile);
        Assert.That(ProjectileMessage.TryRead(ref reader, out var received), Is.True);
        Assert.That(received, Is.EqualTo(sent));
    }

    [TestCase(ProjectileEventKind.Exploded)]
    [TestCase(ProjectileEventKind.Vanished)]
    public void ProjectileEnd(ProjectileEventKind kind)
    {
        var at = StateQuantization.SnapPosition(new Vector3(3.3f, 0.05f, -7.7f));
        var flown = new Projectile { Id = 9, Weapon = WeaponId.Bullpup1, FireTick = SnapshotTick };
        var writer = new BitWriter(_buffer);
        ProjectileMessage.Write(ref writer, new ProjectileEvent(kind, flown, at));

        var reader = Read(writer, MessageType.Projectile);
        Assert.That(ProjectileMessage.TryRead(ref reader, out var received), Is.True);
        var expected = new ProjectileEvent(kind, new Projectile { Id = 9 }, at);
        Assert.That(received, Is.EqualTo(expected), "id and where only");
    }

    [Test]
    public void AttackEvent()
    {
        var end = new PlayerState { Position = new Vector3(-20f, 1.25f, 7.5f) };
        StateQuantization.Snap(ref end);
        var sent = new CombatEvent(
            CombatEventKind.Attacked, 6, 0, WeaponId.Pistol1, AttackKind.Shot, 0, default, end.Position);
        var writer = new BitWriter(_buffer);
        CombatEventMessage.Write(ref writer, sent);

        var reader = Read(writer, MessageType.CombatEvent);
        Assert.That(CombatEventMessage.TryRead(ref reader, out var received), Is.True);
        Assert.That(received, Is.EqualTo(sent));
    }

    [Test]
    public void TruncatedPacketIsRejected()
    {
        var writer = new BitWriter(_buffer);
        WelcomeMessage.Write(ref writer, 1, 2, 3, "Boxyard");

        var reader = new BitReader(_buffer.AsSpan(0, writer.BytesWritten - 2));
        MessageHeader.TryRead(ref reader, out _);
        Assert.That(WelcomeMessage.TryRead(ref reader, out _, out _, out _, out _), Is.False);
    }

    [Test]
    public void UnknownTypeIsRejected()
    {
        var reader = new BitReader([0x0F]);

        Assert.That(MessageHeader.TryRead(ref reader, out _), Is.False);
    }

    private static int MaxSkillCooldownTicks()
    {
        var most = 0;
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            most = Math.Max(most, weapon.Stats.SkillCooldownTicks);
        }

        return most;
    }

    private static int MaxDrawTicks()
    {
        var most = 0;
        foreach (var weapon in WeaponCatalog.Definitions)
        {
            most = Math.Max(most, weapon.Stats.DrawTicks);
        }

        return most;
    }

    /// <summary>Every field set, snapped and with tick fields as a step leaves them.</summary>
    private static PlayerState FullState(int entityId)
    {
        var state = new PlayerState
        {
            EntityId = entityId,
            Body = BodyId.Female,
            Position = new Vector3(1.23f, 0f, -31.5f),
            Velocity = new Vector3(-7.9f, 0f, 0.01f),
            Yaw = 4321,
            HeldButtons = InputButtons.Jump | InputButtons.Reload | InputButtons.Scope | InputButtons.Slide
                | InputButtons.SecondarySlot,
            Stance = Stance.Crawling,
            SlideReadyTick = SnapshotTick + 200,
            SlideEasyUntilTick = SnapshotTick + MovementSettings.SlideEasyTicks,
            CrouchOwedUntilTick = SnapshotTick + MovementSettings.CrouchCostLimitTicks,
            LifeState = LifeState.Alive,
            Health = 63,
            RespawnTick = SnapshotTick + 3,
            SpawnSerial = PlayerState.SpawnSerials - 1,
            Ammo = 7,
            NextAttackTick = SnapshotTick + 1,
            ReloadEndTick = SnapshotTick + Pistol.ReloadTicks,
            Scoped = true,
            ScopeTicks = PlayerCombat.MaxScopeInTicks,
            BloomMilliDegrees = PlayerCombat.MaxBloomMilliDegrees,
            OnGround = true,
            SkillReadyTick = SnapshotTick + 40,
            StrikeReadyTick = SnapshotTick + 300,
            HasHolstered = true,
            HolsteredWeapon = WeaponCatalog.LastId,
            HolsteredAmmo = WeaponCatalog.MaxMagazine,
            HolsteredSkillReadyTick = SnapshotTick + 2,
            Pose = new PlayerPose
            {
                Clip = PoseClip.Strike,
                Phase = 65535,
                FromClip = PoseClip.Death,
                FromPhase = 12345,
                BlendTicks = (byte)PlayerAnimation.BlendTicks,
            },
        };
        StateQuantization.Snap(ref state);
        return state;
    }

    private int SnapshotBytes(in PlayerState player)
    {
        var writer = new BitWriter(_buffer);
        SnapshotMessage.Write(ref writer, SnapshotTick, -3, 0, One(player), One(0), ownerEntityId: 1);
        return writer.BytesWritten;
    }

    private PlayerState RoundTripSnapshot(in PlayerState player, int ownerEntityId)
    {
        var writer = new BitWriter(_buffer);
        SnapshotMessage.Write(ref writer, SnapshotTick, -3, 0.005, One(player), One(2), ownerEntityId);

        var reader = Read(writer, MessageType.Snapshot);
        var read = new PlayerState[MatchLimits.MaxPlayers];
        var roster = new PlayerRoster();
        roster.Set(2, new PlayerInfo(player.EntityId, "Bob", player.Body, 0, 0));
        Assert.That(
            SnapshotMessage.TryRead(ref reader, roster, out var tick, out var slack, out var held, read, out var count,
                out _),
            Is.True);
        Assert.That(tick, Is.EqualTo(SnapshotTick));
        Assert.That(slack, Is.EqualTo(-3));
        Assert.That(held, Is.EqualTo(0.005).Within(1e-9));
        Assert.That(count, Is.EqualTo(1));
        return read[0];
    }

    private BitReader Read(BitWriter writer, MessageType expected)
    {
        Assert.That(writer.HasOverflowed, Is.False);
        var reader = new BitReader(_buffer.AsSpan(0, writer.BytesWritten));
        Assert.That(MessageHeader.TryRead(ref reader, out var type), Is.True);
        Assert.That(type, Is.EqualTo(expected));
        return reader;
    }

    /// <summary>An array of one, for a span argument a collection expression cannot reach.</summary>
    private static T[] One<T>(T item) => [item];
}
