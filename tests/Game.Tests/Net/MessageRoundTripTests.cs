using Game.Combat;
using Game.Movement;
using Game.Net;
using Game.Simulation;

using System;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Net;

public class MessageRoundTripTests
{
    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);
    private const long SnapshotTick = 5000;

    private readonly byte[] _buffer = new byte[PacketLimits.MaxPacketBytes];

    [Test]
    public void ProtocolVersionIsPinned()
    {
        // Changing any layout below must bump ProtocolVersion.Current and update this pin.
        Assert.That(ProtocolVersion.Current, Is.EqualTo(17));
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
        WelcomeMessage.Write(ref writer, 42, 1234567, 0xDEADBEEF, "DevArena");

        var reader = Read(writer, MessageType.Welcome);
        Assert.That(
            WelcomeMessage.TryRead(ref reader, out var entityId, out var tick, out var seed, out var map),
            Is.True);
        Assert.That(entityId, Is.EqualTo(42));
        Assert.That(tick, Is.EqualTo(1234567));
        Assert.That(seed, Is.EqualTo(0xDEADBEEF));
        Assert.That(map, Is.EqualTo("DevArena"));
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
                99, -5, 3, 0, -PitchAngle.MaxDown, InputButtons.Fire | InputButtons.Crouch | InputButtons.Sprint, 5000),
            new PlayerInput(98, 0, 0, 1234, -77, InputButtons.Jump),
        };
        var writer = new BitWriter(_buffer);
        InputMessage.Write(ref writer, inputs, 90);

        var reader = Read(writer, MessageType.Input);
        var read = new PlayerInput[InputMessage.MaxInputs];
        Assert.That(InputMessage.TryRead(ref reader, read, out var count, out var snapshotTick), Is.True);
        Assert.That(count, Is.EqualTo(inputs.Length));
        Assert.That(snapshotTick, Is.EqualTo(90));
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
        InputMessage.Write(ref writer, new[] { new PlayerInput(10, 0, 0, 0) }, long.MinValue);

        var reader = Read(writer, MessageType.Input);
        InputMessage.TryRead(ref reader, new PlayerInput[InputMessage.MaxInputs], out _, out var snapshotTick);
        Assert.That(snapshotTick, Is.EqualTo(long.MinValue));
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
            Velocity = other.Velocity,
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
        owner.SlideTapUntilTick = 0;
        owner.CrouchOwedUntilTick = 0;

        Assert.That(RoundTripSnapshot(owner, 3), Is.EqualTo(owner));
    }

    [Test]
    public void SnapshotTimersCoverTheLongestOne()
    {
        int[] timers =
        {
            WeaponSettings.RespawnTicks, Pistol.ReloadTicks, Pistol.ShotTicks,
            MovementSettings.SlideCooldownTicks, MovementSettings.SlideTapWindowTicks, MovementSettings.SlideEasyTicks,
            MovementSettings.CrouchCostLimitTicks,
        };
        foreach (var ticks in timers)
        {
            Assert.That(ticks, Is.LessThanOrEqualTo(SnapshotMessage.MaxTimerTicks));
        }
    }

    [Test]
    public void PlayerInfo()
    {
        var writer = new BitWriter(_buffer);
        PlayerInfoMessage.Write(ref writer, 77, "Bob");

        var reader = Read(writer, MessageType.PlayerInfo);
        Assert.That(PlayerInfoMessage.TryRead(ref reader, out var entityId, out var name), Is.True);
        Assert.That(entityId, Is.EqualTo(77));
        Assert.That(name, Is.EqualTo("Bob"));
    }

    [Test]
    public void CombatEvent()
    {
        var position = new Vector3(1.5f, 2f, -3.25f);
        var state = new PlayerState { Position = position };
        StateQuantization.Snap(ref state);
        position = state.Position;
        var sent = new CombatEvent(
            CombatEventKind.Hit, 4, 5, WeaponId.Pistol1, AttackKind.Shot, 50, BodyPart.Legs, position);
        var writer = new BitWriter(_buffer);
        CombatEventMessage.Write(ref writer, sent);

        var reader = Read(writer, MessageType.CombatEvent);
        Assert.That(CombatEventMessage.TryRead(ref reader, out var received), Is.True);
        Assert.That(received, Is.EqualTo(sent));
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
        WelcomeMessage.Write(ref writer, 1, 2, 3, "DevArena");

        var reader = new BitReader(_buffer.AsSpan(0, writer.BytesWritten - 2));
        MessageHeader.TryRead(ref reader, out _);
        Assert.That(WelcomeMessage.TryRead(ref reader, out _, out _, out _, out _), Is.False);
    }

    [Test]
    public void UnknownTypeIsRejected()
    {
        var reader = new BitReader(new byte[] { 0x0F });

        Assert.That(MessageHeader.TryRead(ref reader, out _), Is.False);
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
            HeldButtons = InputButtons.Jump | InputButtons.Reload | InputButtons.Scope | InputButtons.Sprint,
            Stance = Stance.Crawling,
            SlideReadyTick = SnapshotTick + 200,
            SlideEasyUntilTick = SnapshotTick + MovementSettings.SlideEasyTicks,
            SlideTapUntilTick = SnapshotTick + MovementSettings.SlideTapWindowTicks,
            CrouchOwedUntilTick = SnapshotTick + MovementSettings.CrouchCostLimitTicks,
            LifeState = LifeState.Alive,
            Health = 63,
            RespawnTick = SnapshotTick + 3,
            SpawnSerial = 250,
            Ammo = 7,
            NextAttackTick = SnapshotTick + 1,
            ReloadEndTick = SnapshotTick + Pistol.ReloadTicks,
            Scoped = true,
            Pose = new PlayerPose
            {
                Clip = PoseClip.GetUp,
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
        SnapshotMessage.Write(ref writer, SnapshotTick, -3, new[] { player }, ownerEntityId: 1);
        return writer.BytesWritten;
    }

    private PlayerState RoundTripSnapshot(in PlayerState player, int ownerEntityId)
    {
        var writer = new BitWriter(_buffer);
        SnapshotMessage.Write(ref writer, SnapshotTick, -3, new[] { player }, ownerEntityId);

        var reader = Read(writer, MessageType.Snapshot);
        var read = new PlayerState[MatchLimits.MaxPlayers];
        Assert.That(SnapshotMessage.TryRead(ref reader, out var tick, out var slack, read, out var count), Is.True);
        Assert.That(tick, Is.EqualTo(SnapshotTick));
        Assert.That(slack, Is.EqualTo(-3));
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
}
