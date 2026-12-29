using Game.Assets;
using Game.Audio;
using Game.Combat;
using Game.Combat.Hits;
using Game.Combat.Scores;
using Game.Combat.Spawning;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Net.Messages;
using Game.Net.Players;
using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Physics;
using Game.Simulation;

using System;

namespace Game.Server;

/// <summary>
/// The authoritative match: takes client inputs, steps every player each tick, judges attacks against
/// rewound hitboxes, kills and respawns, and sends snapshots and events. Allocation-free after
/// construction, except when a player joins.
/// </summary>
public sealed class ServerSession
{
    /// <summary>How often pings are looked at; a score change goes out at once.</summary>
    private static readonly int PingCheckTicks = SimulationRate.ToTicks(2.0);

    /// <summary>A ping that moved less than this since everyone was told is not worth a message.</summary>
    private const int PingChangeMilliseconds = 10;

    /// <summary>Keeps the color draws apart from the voice draws of the same match seed.</summary>
    private const uint ColorSeedSalt = 0xC0102u;

    /// <summary>Snapshot send times kept: longer than any round trip worth measuring.</summary>
    private const int SnapshotTimesCapacity = 1024;

    private readonly ITransport _transport;
    private readonly ITimeSource _time;
    private readonly SendTimes _snapshotTimes = new(SnapshotTimesCapacity);
    private readonly IPhysicsWorld _world;
    private readonly uint _matchSeed;
    private readonly SpawnPoint[] _spawns;
    private readonly SeededRandom _random;

    /// <summary>Death voices only: picking one leaves the spawn sequence of <see cref="_random"/> as it was.</summary>
    private readonly SeededRandom _voiceRandom;
    private readonly SeededRandom _colorRandom;
    private readonly FixedTickLoop _loop = new();
    private readonly ClientSlot[] _slots = new ClientSlot[MatchLimits.MaxPlayers];
    private readonly PlayerState[] _players = new PlayerState[MatchLimits.MaxPlayers];
    private readonly PlayerState[] _snapshotPlayers = new PlayerState[MatchLimits.MaxPlayers];
    private readonly int[] _snapshotSlots = new int[MatchLimits.MaxPlayers];
    private readonly ScoreRow[] _scores = new ScoreRow[MatchLimits.MaxPlayers];
    private readonly PlayerHull[] _hulls = new PlayerHull[MatchLimits.MaxPlayers];
    private readonly int[] _hullIndexOfSlot = new int[MatchLimits.MaxPlayers];
    private readonly PlayerState[] _targets = new PlayerState[MatchLimits.MaxPlayers];
    private readonly int[] _targetSlots = new int[MatchLimits.MaxPlayers];
    private readonly AttackKind[] _attacks = new AttackKind[MatchLimits.MaxPlayers];
    private readonly PlayerInput[] _attackInputs = new PlayerInput[MatchLimits.MaxPlayers];
    private readonly HitboxHistory _history = new(MatchLimits.MaxPlayers);
    private readonly PlayerInput[] _receivedInputs = new PlayerInput[InputMessage.MaxInputs];
    private readonly byte[] _receiveBuffer = new byte[PacketLimits.MaxPacketBytes];
    private readonly byte[] _sendBuffer = new byte[PacketLimits.MaxPacketBytes];
    private readonly uint _tuningHash;
    private readonly string _mapName;
    private int _nextEntityId;

    /// <summary>Real time when the packets now being read arrived.</summary>
    private double _arrivedSeconds;

    /// <param name="mapName">Sent to joining clients; <paramref name="world"/> and the spawns are this map.</param>
    /// <param name="time">Real time, for pings only; the simulation never reads it.</param>
    public ServerSession(
        ITransport transport,
        ITimeSource time,
        IPhysicsWorld world,
        string mapName,
        uint matchSeed,
        ReadOnlySpan<SpawnPoint> spawns)
    {
        if (spawns.IsEmpty)
        {
            throw new ArgumentException("A match needs at least one spawn point.", nameof(spawns));
        }

        _transport = transport;
        _time = time;
        _world = world;
        _matchSeed = matchSeed;
        _mapName = mapName;
        _spawns = spawns.ToArray();
        _random = new SeededRandom(matchSeed);
        _voiceRandom = new SeededRandom(~(ulong)matchSeed);
        _colorRandom = new SeededRandom(((ulong)matchSeed << 32) | ColorSeedSalt);
        _nextEntityId = FirstEntityId(matchSeed);
        _tuningHash = Tuning.Hash();
        for (var i = 0; i < _slots.Length; i++)
        {
            _slots[i] = new ClientSlot();
        }
    }

    public long CurrentTick { get; private set; }

    public int PlayerCount
    {
        get
        {
            var count = 0;
            for (var i = 0; i < _slots.Length; i++)
            {
                count += _slots[i].IsPlaying ? 1 : 0;
            }

            return count;
        }
    }

    public bool TryGetPlayer(int entityId, out PlayerState player)
    {
        var index = FindSlotIndexByEntity(entityId);
        player = index < 0 ? default : _players[index];
        return index >= 0;
    }

    public string? GetPlayerName(int entityId)
    {
        var index = FindSlotIndexByEntity(entityId);
        return index < 0 ? null : _slots[index].Name;
    }

    /// <summary>The player's <see cref="PlayerColors"/> index, or -1 if no one has that id.</summary>
    public int GetColor(int entityId)
    {
        var index = FindSlotIndexByEntity(entityId);
        return index < 0 ? -1 : _slots[index].Color;
    }

    /// <summary>The player's <see cref="DeathVoices"/> index, or -1 if no one has that id.</summary>
    public int GetDeathVoice(int entityId)
    {
        var index = FindSlotIndexByEntity(entityId);
        return index < 0 ? -1 : _slots[index].DeathVoice;
    }

    /// <summary>Runs as many ticks as the elapsed real time asks for.</summary>
    public void Update(double elapsedSeconds)
    {
        var ticks = _loop.Advance(elapsedSeconds);
        for (var i = 0; i < ticks; i++)
        {
            Tick();
        }

        _transport.Flush();
    }

    public void Tick()
    {
        ReceiveAll();
        CurrentTick++;
        RespawnTheDue();
        StepPlayers();
        RecordHistory();
        ResolveAttacks();
        if (SimulationRate.IsSnapshotTick(CurrentTick))
        {
            SendSnapshots();
        }

        if (CurrentTick % PingCheckTicks == 0 && HasPingMoved())
        {
            BroadcastScoreboard();
        }
    }

    private void ReceiveAll()
    {
        _transport.Poll();
        _arrivedSeconds = _time.NowSeconds;
        while (_transport.TryReceive(_receiveBuffer, out var packet))
        {
            if (packet.Kind == TransportEventKind.Disconnected)
            {
                Leave(FindSlotIndex(packet.PeerId));
            }
            else if (packet.Kind == TransportEventKind.Data)
            {
                HandleData(packet.PeerId, _receiveBuffer.AsSpan(0, packet.Length));
            }
        }
    }

    private void HandleData(int peerId, ReadOnlySpan<byte> data)
    {
        var reader = new BitReader(data);
        if (!MessageHeader.TryRead(ref reader, out var type))
        {
            return;
        }

        if (type == MessageType.Hello && HelloMessage.TryReadVersion(ref reader, out var version))
        {
            HandleHello(peerId, version, ref reader);
        }
        else if (type == MessageType.Input
            && InputMessage.TryRead(
                ref reader, _receivedInputs, out var count, out var newestSnapshotTick, out var snapshotHeld))
        {
            HandleInputs(peerId, count, newestSnapshotTick, snapshotHeld);
        }
    }

    private void HandleHello(int peerId, int protocolVersion, ref BitReader reader)
    {
        // Other tuning plays differently and breaks prediction: as good as another version.
        if (protocolVersion != ProtocolVersion.Current
            || !HelloMessage.TryReadRest(ref reader, out var tuningHash, out var name, out var body)
            || tuningHash != _tuningHash)
        {
            Reject(peerId, RejectReason.VersionMismatch);
            return;
        }

        var slotIndex = FindSlotIndex(peerId);
        if (slotIndex >= 0)
        {
            SendWelcome(slotIndex);
            return;
        }

        slotIndex = FindFreeSlotIndex();
        if (slotIndex < 0)
        {
            Reject(peerId, RejectReason.ServerFull);
            return;
        }

        Join(slotIndex, peerId, name, body);
    }

    /// <summary>Welcome and names go first, then everyone hears of the newcomer and sees them spawn.</summary>
    private void Join(int slotIndex, int peerId, string name, BodyId body)
    {
        TakenVoicesAndColors(out var takenVoices, out var takenColors);
        _slots[slotIndex].Start(
            peerId,
            name,
            FreeIndex.Pick(takenVoices, DeathVoices.Count, _voiceRandom),
            FreeIndex.Pick(takenColors, PlayerColors.Count, _colorRandom));
        ForgetDamageFrom(slotIndex);
        _history.Clear(slotIndex);
        _players[slotIndex] = new PlayerState { EntityId = TakeEntityId(), Body = body, LifeState = LifeState.Dead };
        SendWelcome(slotIndex);
        var writer = new BitWriter(_sendBuffer);
        PlayerInfoMessage.Write(ref writer, slotIndex, InfoOf(slotIndex));
        BroadcastExcept(peerId, writer);
        writer = new BitWriter(_sendBuffer);
        ScoreboardMessage.Write(ref writer, _scores.AsSpan(0, CollectScores()));
        BroadcastExcept(peerId, writer);
        var spawn = PickSpawn(slotIndex);
        Spawn(slotIndex, spawn < 0 ? 0 : spawn);
    }

    private void SendWelcome(int slotIndex)
    {
        var peerId = _slots[slotIndex].PeerId;
        var writer = new BitWriter(_sendBuffer);
        WelcomeMessage.Write(ref writer, _players[slotIndex].EntityId, CurrentTick, _matchSeed, _mapName);
        Send(peerId, writer);
        SendNamesTo(peerId);
        writer = new BitWriter(_sendBuffer);
        ScoreboardMessage.Write(ref writer, _scores.AsSpan(0, CollectScores()));
        Send(peerId, writer);
    }

    private void Leave(int slotIndex)
    {
        if (slotIndex < 0)
        {
            return;
        }

        _slots[slotIndex].Stop();
        ForgetDamageFrom(slotIndex);
        BroadcastScoreboard();
    }

    /// <summary>The slot will hold someone else: nobody's assist should go to them.</summary>
    private void ForgetDamageFrom(int slotIndex)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            _slots[i].DamagedBy = Scoring.Without(_slots[i].DamagedBy, slotIndex);
        }
    }

    /// <summary>Death voices and colors of everyone playing, as <see cref="FreeIndex.Pick"/> masks.</summary>
    private void TakenVoicesAndColors(out uint voices, out uint colors)
    {
        voices = 0u;
        colors = 0u;
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying)
            {
                voices |= 1u << _slots[i].DeathVoice;
                colors |= 1u << _slots[i].Color;
            }
        }
    }

    private PlayerInfo InfoOf(int slotIndex) => new(
        _players[slotIndex].EntityId,
        _slots[slotIndex].Name,
        _players[slotIndex].Body,
        _slots[slotIndex].DeathVoice,
        _slots[slotIndex].Color);

    private void SendNamesTo(int peerId)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying)
            {
                var writer = new BitWriter(_sendBuffer);
                PlayerInfoMessage.Write(ref writer, i, InfoOf(i));
                Send(peerId, writer);
            }
        }
    }

    /// <summary>
    /// Ids start where the seed says, so the first player of each match gets a different color (it follows the
    /// id); 0 is never an id.
    /// </summary>
    public static int FirstEntityId(uint matchSeed) => 1 + (int)(matchSeed % MatchLimits.MaxEntityId);

    private int TakeEntityId()
    {
        var id = _nextEntityId;
        _nextEntityId = _nextEntityId == MatchLimits.MaxEntityId ? 1 : _nextEntityId + 1;
        return id;
    }

    private void Reject(int peerId, RejectReason reason)
    {
        var writer = new BitWriter(_sendBuffer);
        RejectedMessage.Write(ref writer, reason);
        Send(peerId, writer);
        _transport.Disconnect(peerId);
    }

    private void HandleInputs(int peerId, int count, long newestSnapshotTick, double snapshotHeldSeconds)
    {
        var slot = FindSlot(peerId);
        if (slot == null)
        {
            return;
        }

        var newestTick = _receivedInputs[0].Tick;
        var isNewest = slot.NewestInputTick == null || newestTick > slot.NewestInputTick;
        if (isNewest && newestSnapshotTick != long.MinValue && newestSnapshotTick <= CurrentTick)
        {
            slot.ViewDelayEstimateTicks = LagCompensation.EstimateViewDelayTicks(newestTick, newestSnapshotTick);
            AddPingSample(slot, newestSnapshotTick, snapshotHeldSeconds);
        }

        if (isNewest)
        {
            slot.NewestInputArrivedSeconds = _arrivedSeconds;
        }

        for (var i = 0; i < count; i++)
        {
            var input = _receivedInputs[i];
            if (InputRules.CanAccept(input.Tick, CurrentTick))
            {
                var viewDelay = LagCompensation.Validate(input.ViewDelay, slot.ViewDelayEstimateTicks);
                slot.Inputs.Set(input.Tick, input.WithViewDelay(viewDelay));
            }
        }

        var newest = Math.Min(newestTick, CurrentTick + InputRules.MaxInputLeadTicks);
        if (slot.NewestInputTick == null || newest > slot.NewestInputTick)
        {
            slot.NewestInputTick = newest;
        }
    }

    private void AddPingSample(ClientSlot slot, long snapshotTick, double heldSeconds)
    {
        if (!_snapshotTimes.TryGet(snapshotTick, out var sentSeconds))
        {
            return;
        }

        var milliseconds = SmoothedPing.RoundTripMilliseconds(sentSeconds, _arrivedSeconds, heldSeconds);
        if (!double.IsNaN(milliseconds))
        {
            slot.Ping.Add(milliseconds);
        }
    }

    private void RespawnTheDue()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (!_slots[i].IsPlaying || !DamageRules.IsRespawnDue(_players[i], CurrentTick))
            {
                continue;
            }

            var spawn = PickSpawn(i);
            if (spawn >= 0)
            {
                Spawn(i, spawn);
            }
        }
    }

    private int PickSpawn(int slotIndex)
    {
        var count = CollectPlayers(_snapshotPlayers);
        return SpawnPicker.Pick(
            _spawns, _snapshotPlayers.AsSpan(0, count), _players[slotIndex].EntityId, _slots[slotIndex].LastSpawn,
            _random);
    }

    private void Spawn(int slotIndex, int spawnIndex)
    {
        DamageRules.Respawn(ref _players[slotIndex], _spawns[spawnIndex]);
        _slots[slotIndex].LastSpawn = spawnIndex;
        _slots[slotIndex].DamagedBy = 0;
        var player = _players[slotIndex];
        Broadcast(new CombatEvent(
            CombatEventKind.Spawned, 0, player.EntityId, default, AttackKind.None, 0, default, player.Position));
    }

    /// <summary>In slot order, each against the map and the others where they are now.</summary>
    private void StepPlayers()
    {
        var hullCount = CollectHulls();
        for (var i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            _attacks[i] = AttackKind.None;
            if (!slot.IsPlaying)
            {
                continue;
            }

            if (!slot.Inputs.TryGet(CurrentTick, out var input))
            {
                input = slot.LastInput.WithTick(CurrentTick);
            }

            var scene = new CollisionScene(_world, _hulls.AsSpan(0, hullCount), _players[i].EntityId);
            _attacks[i] = PlayerSimulation.Step(ref _players[i], input, scene);
            _attackInputs[i] = input.WithYaw(_players[i].Yaw);
            slot.LastInput = input;
            if (_hullIndexOfSlot[i] >= 0)
            {
                _hulls[_hullIndexOfSlot[i]] = PlayerHull.Of(_players[i]);
            }
        }
    }

    private int CollectHulls()
    {
        var count = 0;
        for (var i = 0; i < _slots.Length; i++)
        {
            _hullIndexOfSlot[i] = -1;
            if (_slots[i].IsPlaying && _players[i].IsAlive)
            {
                _hullIndexOfSlot[i] = count;
                _hulls[count++] = PlayerHull.Of(_players[i]);
            }
        }

        return count;
    }

    private void RecordHistory()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying)
            {
                _history.Record(i, CurrentTick, _players[i]);
            }
        }
    }

    private void ResolveAttacks()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_attacks[i] != AttackKind.None)
            {
                ResolveAttack(i, _attacks[i], _attackInputs[i]);
            }
        }
    }

    /// <summary>
    /// The attacker is not rewound: the attack starts at their eye this tick. Everyone else is rewound to
    /// what the attacker saw, but only in the same life as now.
    /// </summary>
    private void ResolveAttack(int attackerSlot, AttackKind attack, in PlayerInput input)
    {
        var targetTime = CurrentTick - input.ViewDelayTicks;
        var count = 0;
        for (var i = 0; i < _slots.Length; i++)
        {
            if (i == attackerSlot || !_slots[i].IsPlaying || !_players[i].IsAlive
                || !_history.TrySample(i, targetTime, out var past)
                || !past.IsAlive || past.SpawnSerial != _players[i].SpawnSerial)
            {
                continue;
            }

            _targets[count] = past;
            _targetSlots[count++] = i;
        }

        var attacker = _players[attackerSlot];
        var direction = Aim.Direction(input.Yaw, input.Pitch);
        var targets = _targets.AsSpan(0, count);
        var range = WeaponCatalog.Stats(attacker.Weapon).Range;
        var hit = AttackResolver.FindTarget(
            Aim.Eye(attacker), direction, range, _world, targets, out var part, out var end);
        BroadcastExcept(_slots[attackerSlot].PeerId, new CombatEvent(
            CombatEventKind.Attacked, attacker.EntityId, 0, attacker.Weapon, attack, 0, BodyPart.Chest, end));
        if (hit >= 0)
        {
            Damage(attackerSlot, _targetSlots[hit], attack, part);
        }
    }

    private void Damage(int attackerSlot, int victimSlot, AttackKind attack, BodyPart part)
    {
        var attacker = _players[attackerSlot];
        var weapon = attacker.Weapon;
        var damage = DamageRules.Damage(weapon, attack, part);
        var killed = DamageRules.Apply(ref _players[victimSlot], damage, CurrentTick);
        var victim = _players[victimSlot];
        _slots[victimSlot].DamagedBy = Scoring.WithDamageFrom(_slots[victimSlot].DamagedBy, attackerSlot);
        var hit = new CombatEvent(
            CombatEventKind.Hit, attacker.EntityId, victim.EntityId, weapon, attack, damage, part, attacker.Position);
        Send(_slots[attackerSlot].PeerId, hit);
        Send(_slots[victimSlot].PeerId, hit);
        if (killed)
        {
            Broadcast(new CombatEvent(
                CombatEventKind.Killed, attacker.EntityId, victim.EntityId, weapon, attack, damage, part,
                victim.Position));
            Score(attackerSlot, victimSlot);
        }
    }

    private void Score(int killerSlot, int victimSlot)
    {
        var damagedBy = _slots[victimSlot].DamagedBy;
        _slots[killerSlot].Kills++;
        _slots[victimSlot].Deaths++;
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying && Scoring.IsAssist(damagedBy, i, killerSlot))
            {
                _slots[i].Assists++;
            }
        }

        BroadcastScoreboard();
    }

    private bool HasPingMoved()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (slot.IsPlaying && Math.Abs(slot.PingMilliseconds - slot.SentPingMilliseconds) >= PingChangeMilliseconds)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Everyone's score to everyone, and remembers the pings told.</summary>
    private void BroadcastScoreboard()
    {
        var writer = new BitWriter(_sendBuffer);
        ScoreboardMessage.Write(ref writer, _scores.AsSpan(0, CollectScores()));
        BroadcastExcept(-1, writer);
        for (var i = 0; i < _slots.Length; i++)
        {
            _slots[i].SentPingMilliseconds = _slots[i].PingMilliseconds;
        }
    }

    private int CollectScores()
    {
        var count = 0;
        for (var i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (slot.IsPlaying)
            {
                _scores[count++] = new ScoreRow(
                    _players[i].EntityId, slot.Kills, slot.Deaths, slot.Assists, slot.PingMilliseconds);
            }
        }

        return count;
    }

    private void SendSnapshots()
    {
        var count = CollectPlayers(_snapshotPlayers);
        var now = _time.NowSeconds;
        _snapshotTimes.Record(CurrentTick, now);
        for (var i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (!slot.IsPlaying)
            {
                continue;
            }

            var writer = new BitWriter(_sendBuffer);
            SnapshotMessage.Write(
                ref writer, CurrentTick, InputSlack(slot), InputHeldSeconds(slot, now),
                _snapshotPlayers.AsSpan(0, count), _snapshotSlots.AsSpan(0, count), _players[i].EntityId);
            _transport.Send(slot.PeerId, Channel.Unreliable, _sendBuffer.AsSpan(0, writer.BytesWritten));
        }
    }

    /// <summary>Everyone playing into <paramref name="output"/>, their slots into the snapshot slots.</summary>
    private int CollectPlayers(PlayerState[] output)
    {
        var count = 0;
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying)
            {
                _snapshotSlots[count] = i;
                output[count++] = _players[i];
            }
        }

        return count;
    }

    /// <summary>Since the newest input arrived; NaN before any.</summary>
    private static double InputHeldSeconds(ClientSlot slot, double now) =>
        slot.NewestInputTick == null ? double.NaN : now - slot.NewestInputArrivedSeconds;

    private int InputSlack(ClientSlot slot)
    {
        if (slot.NewestInputTick is not long newest)
        {
            return SnapshotMessage.UnknownSlack;
        }

        return (int)Math.Clamp(newest - CurrentTick, SnapshotMessage.UnknownSlack + 1, SnapshotMessage.MaxSlack);
    }

    private void Send(int peerId, in CombatEvent combatEvent)
    {
        var writer = new BitWriter(_sendBuffer);
        CombatEventMessage.Write(ref writer, combatEvent);
        Send(peerId, writer);
    }

    private void Broadcast(in CombatEvent combatEvent)
    {
        BroadcastExcept(-1, combatEvent);
    }

    private void BroadcastExcept(int skippedPeerId, in CombatEvent combatEvent)
    {
        var writer = new BitWriter(_sendBuffer);
        CombatEventMessage.Write(ref writer, combatEvent);
        BroadcastExcept(skippedPeerId, writer);
    }

    private void BroadcastExcept(int skippedPeerId, BitWriter writer)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying && _slots[i].PeerId != skippedPeerId)
            {
                Send(_slots[i].PeerId, writer);
            }
        }
    }

    private void Send(int peerId, BitWriter writer)
    {
        _transport.Send(peerId, Channel.Reliable, _sendBuffer.AsSpan(0, writer.BytesWritten));
    }

    private ClientSlot? FindSlot(int peerId)
    {
        var index = FindSlotIndex(peerId);
        return index < 0 ? null : _slots[index];
    }

    private int FindSlotIndex(int peerId)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying && _slots[i].PeerId == peerId)
            {
                return i;
            }
        }

        return -1;
    }

    private int FindSlotIndexByEntity(int entityId)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying && _players[i].EntityId == entityId)
            {
                return i;
            }
        }

        return -1;
    }

    private int FindFreeSlotIndex()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (!_slots[i].IsPlaying)
            {
                return i;
            }
        }

        return -1;
    }
}
