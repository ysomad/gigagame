using System;

using Game.Audio;
using Game.Combat;
using Game.Combat.Explosions;
using Game.Combat.Hits;
using Game.Combat.Pickups;
using Game.Combat.Projectiles;
using Game.Combat.Scores;
using Game.Combat.Spawning;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Net.Messages;
using Game.Net.Ping;
using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Physics;
using Game.Players;
using Game.Simulation;

using Godot;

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

    /// <summary>Keeps the gun mishap draws apart from the other draws of the same match seed.</summary>
    private const uint MishapSeedSalt = 0xB00Du;

    /// <summary>Damage a combat event can carry; more still hurts, the event just says this much.</summary>
    private const int MaxEventDamage = 255;

    /// <summary>
    /// A projectile explodes this far back along its flight from where it hit, so the wall it hit does not shield
    /// the bodies in front of it.
    /// </summary>
    private const float BlastStandOff = 0.05f;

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

    /// <summary>Gun mishaps only, so a blown-up gun leaves the other sequences as they were.</summary>
    private readonly SeededRandom _mishapRandom;
    private readonly WeaponPickup[] _pickups;

    /// <summary>Per pickup, the tick it is back at; at or before now it lies on the map.</summary>
    private readonly long[] _pickupReadyTicks;

    /// <summary>One attack's damage per victim slot, summed over its pellets or pieces.</summary>
    private readonly int[] _attackDamage = new int[MatchLimits.MaxPlayers];
    private readonly BodyPart[] _attackPart = new BodyPart[MatchLimits.MaxPlayers];

    /// <summary>One explosion's push per victim slot.</summary>
    private readonly Vector3[] _blastPush = new Vector3[MatchLimits.MaxPlayers];

    /// <summary>
    /// Hit points each killer gets back this tick, given once every attack is resolved: a heal in the middle would
    /// let the lower slot survive a trade.
    /// </summary>
    private readonly int[] _killHeals = new int[MatchLimits.MaxPlayers];
    private readonly ProjectilePool _projectiles = new();
    private readonly FixedTickLoop _loop = new();
    private readonly ClientSlot[] _slots = new ClientSlot[MatchLimits.MaxPlayers];
    private readonly PlayerState[] _players = new PlayerState[MatchLimits.MaxPlayers];
    private readonly PlayerState[] _snapshotPlayers = new PlayerState[MatchLimits.MaxPlayers];
    private readonly int[] _snapshotSlots = new int[MatchLimits.MaxPlayers];
    private readonly ScoreRow[] _scores = new ScoreRow[MatchLimits.MaxPlayers];
    private readonly PlayerHull[] _hulls = new PlayerHull[MatchLimits.MaxPlayers];
    private readonly int[] _hullIndexOfSlot = new int[MatchLimits.MaxPlayers];
    private readonly PlayerState[] _targets = new PlayerState[MatchLimits.MaxPlayers];
    private readonly HitboxCache _hitboxes = new(MatchLimits.MaxPlayers);
    private readonly int[] _targetSlots = new int[MatchLimits.MaxPlayers];
    private readonly AttackKind[] _attacks = new AttackKind[MatchLimits.MaxPlayers];
    private readonly PlayerInput[] _attackInputs = new PlayerInput[MatchLimits.MaxPlayers];

    /// <summary>Per slot: the use key was pressed this tick.</summary>
    private readonly bool[] _usePressed = new bool[MatchLimits.MaxPlayers];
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
        ReadOnlySpan<SpawnPoint> spawns,
        ReadOnlySpan<WeaponPickup> pickups = default)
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
        _mishapRandom = new SeededRandom(((ulong)matchSeed << 32) | MishapSeedSalt);
        if (pickups.Length > PickupRules.MaxPickups)
        {
            throw new ArgumentException($"At most {PickupRules.MaxPickups} pickups.", nameof(pickups));
        }

        _pickups = pickups.ToArray();
        _pickupReadyTicks = new long[_pickups.Length];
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
        StepProjectiles();
        HealKillers();
        PickUpWeapons();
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
        for (var i = 0; i < _slots.Length; i++)
        {
            _slots[i].InputPacketsThisTick = 0;
        }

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
            && TakeInputPacket(peerId)
            && InputMessage.TryRead(
                ref reader, _receivedInputs, out var count, out var newestSnapshotTick, out var snapshotHeld))
        {
            HandleInputs(peerId, count, newestSnapshotTick, snapshotHeld);
        }
    }

    /// <summary>Counts an input packet from a player; false past this tick's budget, or from no player.</summary>
    private bool TakeInputPacket(int peerId)
    {
        var slot = FindSlot(peerId);
        if (slot == null || slot.InputPacketsThisTick >= InputRules.MaxInputPacketsPerTick)
        {
            return false;
        }

        slot.InputPacketsThisTick++;
        return true;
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
        for (var i = 0; i < ProjectilePool.Capacity; i++)
        {
            if (_projectiles.IsActive(i))
            {
                var flying = _projectiles[i];
                Send(peerId, new ProjectileEvent(ProjectileEventKind.Launched, flying, flying.Origin));
            }
        }
    }

    private void Leave(int slotIndex)
    {
        if (slotIndex < 0)
        {
            return;
        }

        _slots[slotIndex].Stop();
        ForgetDamageFrom(slotIndex);
        VanishProjectilesOf(slotIndex);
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
        _slots[slotIndex].ShotsWithWeapon = 0;
        _slots[slotIndex].ShotsWithHolstered = 0;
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
            _usePressed[i] = false;
            if (!slot.IsPlaying)
            {
                continue;
            }

            if (!slot.Inputs.TryGet(CurrentTick, out var input))
            {
                input = slot.LastInput.WithTick(CurrentTick);
            }

            var scene = new CollisionScene(_world, _hulls.AsSpan(0, hullCount), _players[i].EntityId);
            var fallingBefore = _players[i].Velocity.Y;
            var heldBefore = _players[i].Weapon;
            _usePressed[i] = PickupRules.IsUsePressed(_players[i], input);
            _attacks[i] = PlayerSimulation.Step(ref _players[i], input, scene);
            if (_players[i].Weapon != heldBefore)
            {
                slot.SwapWeapons();
            }

            Fall(i, fallingBefore);
            _attackInputs[i] = input.WithYaw(_players[i].Yaw);
            slot.LastInput = input;
            if (_hullIndexOfSlot[i] >= 0)
            {
                _hulls[_hullIndexOfSlot[i]] = PlayerHull.Of(_players[i]);
            }
        }
    }

    /// <summary>A hard landing hurts and falling out of the map kills: a self kill without an attack.</summary>
    private void Fall(int slotIndex, float velocityYBefore)
    {
        ref var player = ref _players[slotIndex];
        var damage = FallDamage.IsOutOfMap(player.Position)
            ? WeaponSettings.MaxHealth
            : FallDamage.Damage(velocityYBefore, player.Velocity.Y);
        if (!DamageRules.Apply(ref player, damage, CurrentTick))
        {
            return;
        }

        Broadcast(new CombatEvent(
            CombatEventKind.Killed, player.EntityId, player.EntityId, player.Weapon, AttackKind.None,
            Math.Min(damage, MaxEventDamage), BodyPart.Legs, player.Position));
        Score(slotIndex, slotIndex);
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

    /// <summary>Only snapshot ticks: rewinds blend those alone (<see cref="HitboxHistory.TrySample"/>).</summary>
    private void RecordHistory()
    {
        if (!SimulationRate.IsSnapshotTick(CurrentTick))
        {
            return;
        }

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
    /// what the attacker saw, but only in the same life as now. A gun that may blow up is checked first; a skill
    /// does what the weapon's skill does. A shot strays as the step that fired it worked out
    /// (<see cref="ShotSpread"/>), its pellets round that. A weapon firing projectiles launches one instead, flown
    /// against the bodies as they are now (<see cref="StepProjectiles"/>).
    /// </summary>
    private void ResolveAttack(int attackerSlot, AttackKind attack, in PlayerInput input)
    {
        if (attack == AttackKind.Shot && WeaponCatalog.Stats(_players[attackerSlot].Weapon).FiresProjectiles)
        {
            Launch(attackerSlot, input);
            return;
        }

        var count = CollectTargets(attackerSlot, CurrentTick - input.ViewDelayTicks);
        var targets = _targets.AsSpan(0, count);
        _hitboxes.Reset(targets);
        var attacker = _players[attackerSlot];
        var definition = WeaponCatalog.Of(attacker.Weapon);
        var stats = definition.Stats;
        var aim = Aim.Direction(input.Yaw, input.Pitch);
        if (attack == AttackKind.Strike)
        {
            Strike(attackerSlot, Aim.Eye(attacker), aim, targets);
            return;
        }

        if (attack == AttackKind.Skill)
        {
            return;
        }

        var shot = ++_slots[attackerSlot].ShotsWithWeapon;
        if (attacker.IsAlive && GunExplosion.MayExplode(stats, shot)
            && GunExplosion.Explodes(stats, shot, _mishapRandom.NextFloat()))
        {
            Explode(attackerSlot, attack, Aim.Eye(attacker), aim, targets);
            return;
        }

        Array.Clear(_attackDamage);
        var eye = Aim.Eye(attacker);
        var center = eye;
        var direction = ShotSpread.Direction(aim, attacker.ShotSpread, _matchSeed, attacker.EntityId, input.Tick);
        var spread = stats.PelletSpreadFor(attacker.Scoped);
        var range = stats.RangeFor(attacker.Scoped);
        for (var pellet = 0; pellet < stats.Pellets; pellet++)
        {
            var pelletDirection = PelletPattern.Direction(direction, pellet, stats.Pellets, spread);
            var hit = AttackResolver.FindTarget(
                eye, pelletDirection, range, stats.BulletRadius, _world, targets, _hitboxes, pellet == 0, out var part,
                out var end);
            center = pellet == 0 ? end : center;
            if (hit >= 0)
            {
                AddDamage(_targetSlots[hit], DamageRules.Damage(attacker.Weapon, attack, part), part);
            }
        }

        BroadcastExcept(_slots[attackerSlot].PeerId, new CombatEvent(
            CombatEventKind.Attacked, attacker.EntityId, 0, attacker.Weapon, attack, 0, BodyPart.Chest, center,
            IsNoScope(attacker, attack)));
        DealAttackDamage(attackerSlot, attack);
    }

    /// <summary>A shot of a weapon with a scope, fired without looking through it.</summary>
    private static bool IsNoScope(in PlayerState attacker, AttackKind attack) =>
        attack == AttackKind.Shot && !attacker.Scoped && WeaponCatalog.Of(attacker.Weapon).Optic == WeaponOptic.Scope;

    /// <summary>Living players other than the attacker as they were at <paramref name="targetTime"/>.</summary>
    private int CollectTargets(int attackerSlot, double targetTime)
    {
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

        return count;
    }

    /// <summary>
    /// The gun blows up: its holder dies, a self kill everyone sees (and draws as the gun bursting), whoever stands in
    /// its blast in sight of it dies too, and its pieces fly where every client will throw the drawn ones, hurting whom
    /// they hit first.
    /// </summary>
    private void Explode(
        int holderSlot, AttackKind attack, Vector3 eye, Vector3 aim, ReadOnlySpan<PlayerState> targets)
    {
        var holder = _players[holderSlot];
        var stats = WeaponCatalog.Stats(holder.Weapon);
        DamageRules.Apply(ref _players[holderSlot], WeaponSettings.MaxHealth, CurrentTick);
        Broadcast(new CombatEvent(
            CombatEventKind.Killed, holder.EntityId, holder.EntityId, holder.Weapon, attack, WeaponSettings.MaxHealth,
            BodyPart.Chest, holder.Position));
        Score(holderSlot, holderSlot);

        Array.Clear(_attackDamage);
        var origin = GunExplosion.Origin(eye, aim);
        for (var i = 0; i < targets.Length; i++)
        {
            if (GunExplosion.IsInBlast(stats, origin, targets[i])
                && !Blast.IsShielded(_world, origin, targets[i]))
            {
                AddDamage(_targetSlots[i], WeaponSettings.MaxHealth, BodyPart.Chest);
            }
        }

        var pieces = Math.Min(stats.FragmentCount, GunExplosion.MaxFragments);
        for (var i = 0; i < pieces; i++)
        {
            var direction = GunExplosion.FragmentDirection(_matchSeed, holder.EntityId, holder.SpawnSerial, i);
            var hit = AttackResolver.FindTarget(
                origin, direction, stats.FragmentRange, 0f, _world, targets, _hitboxes, false, out var part, out _);
            if (hit >= 0)
            {
                AddDamage(_targetSlots[hit], stats.FragmentDamage, part);
            }
        }

        DealAttackDamage(holderSlot, attack);
    }

    /// <summary>
    /// A blow from the eye along the aim, against the targets as the striker saw them: the nearest body in its
    /// wide reach (<see cref="StrikeRules.FindTarget"/>) is hurt and, if still standing, pushed away. Everyone else
    /// hears it.
    /// </summary>
    private void Strike(int attackerSlot, Vector3 eye, Vector3 aim, ReadOnlySpan<PlayerState> targets)
    {
        var attacker = _players[attackerSlot];
        Array.Clear(_attackDamage);
        var hit = StrikeRules.FindTarget(eye, aim, _world, targets, out var end);
        var part = BodyPart.Chest;
        BroadcastExcept(_slots[attackerSlot].PeerId, new CombatEvent(
            CombatEventKind.Attacked, attacker.EntityId, 0, attacker.Weapon, AttackKind.Strike, 0, part, end));
        if (hit < 0)
        {
            return;
        }

        var victimSlot = _targetSlots[hit];
        AddDamage(victimSlot, DamageRules.Damage(attacker.Weapon, AttackKind.Strike, part), part);
        DealAttackDamage(attackerSlot, AttackKind.Strike);
        StrikeRules.Push(ref _players[victimSlot], aim);
    }

    /// <summary>Adds to a victim's share of this attack; the part shown is the worst one hit.</summary>
    private void AddDamage(int victimSlot, int damage, BodyPart part)
    {
        var first = _attackDamage[victimSlot] == 0;
        _attackDamage[victimSlot] += damage;
        _attackPart[victimSlot] = first || part == BodyPart.Head ? part : _attackPart[victimSlot];
    }

    /// <summary>One hit, and a kill if it was one, per victim of this attack, by the weapon in hand.</summary>
    private void DealAttackDamage(int attackerSlot, AttackKind attack) =>
        DealAttackDamage(attackerSlot, _players[attackerSlot].Weapon, attack, _players[attackerSlot].Position);

    /// <summary>
    /// The same by <paramref name="weapon"/>, whatever is in hand now; victims are shown the hurt coming from
    /// <paramref name="source"/>.
    /// </summary>
    private void DealAttackDamage(int attackerSlot, WeaponId weapon, AttackKind attack, Vector3 source)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_attackDamage[i] > 0)
            {
                Damage(attackerSlot, i, weapon, attack, _attackPart[i], _attackDamage[i], source);
            }
        }
    }

    private void Damage(
        int attackerSlot, int victimSlot, WeaponId weapon, AttackKind attack, BodyPart part, int damage, Vector3 source)
    {
        var attacker = _players[attackerSlot];
        var killed = DamageRules.Apply(ref _players[victimSlot], damage, CurrentTick);
        var victim = _players[victimSlot];
        var shown = Math.Min(damage, MaxEventDamage);
        var hit = new CombatEvent(
            CombatEventKind.Hit, attacker.EntityId, victim.EntityId, weapon, attack, shown, part, source);
        if (attackerSlot != victimSlot)
        {
            // Hurting yourself (your own blast) is no assist on your own death, and one Hit is enough.
            _slots[victimSlot].DamagedBy = Scoring.WithDamageFrom(_slots[victimSlot].DamagedBy, attackerSlot);
            Send(_slots[attackerSlot].PeerId, hit);
        }

        Send(_slots[victimSlot].PeerId, hit);
        if (killed)
        {
            var noScope = attackerSlot != victimSlot && IsNoScope(attacker, attack);
            Broadcast(new CombatEvent(
                CombatEventKind.Killed, attacker.EntityId, victim.EntityId, weapon, attack, shown, part,
                victim.Position, noScope));
            Score(attackerSlot, victimSlot);
        }
    }

    /// <summary>A projectile from the eye along the aim, flown by the next sweep; none when too many fly.</summary>
    private void Launch(int ownerSlot, in PlayerInput input)
    {
        var projectile = ProjectileFlight.Launch(_projectiles.NextId, ownerSlot, _players[ownerSlot], input);
        if (_projectiles.TryAdd(projectile, out var index))
        {
            Broadcast(new ProjectileEvent(ProjectileEventKind.Launched, _projectiles[index], projectile.Origin));
        }
    }

    /// <summary>
    /// Every projectile flies on to now against the map and the living bodies as they are now, not rewound; one
    /// launched this tick first flies its catch-up (<see cref="ProjectileFlight.CatchUpSteps"/>). Those that hit
    /// something or ran out of time explode.
    /// </summary>
    private void StepProjectiles()
    {
        if (_projectiles.Count == 0)
        {
            return;
        }

        var targets = _targets.AsSpan(0, CollectPresentTargets());
        for (var i = 0; i < ProjectilePool.Capacity; i++)
        {
            if (!_projectiles.IsActive(i))
            {
                continue;
            }

            ref var projectile = ref _projectiles[i];
            var from = projectile.SweptTick < projectile.FireTick ? projectile.LaunchTime : projectile.SweptTick;
            projectile.SweptTick = CurrentTick;
            if (!ProjectileFlight.Step(projectile, from, CurrentTick, _world, targets, out var target, out var impact))
            {
                continue;
            }

            var exploded = projectile;
            _projectiles.Remove(i);
            ExplodeProjectile(exploded, target >= 0 ? _targetSlots[target] : -1, impact);
            targets = _targets.AsSpan(0, CollectPresentTargets());
        }
    }

    /// <summary>Living players as they are now, with their slots.</summary>
    private int CollectPresentTargets()
    {
        var count = 0;
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying && _players[i].IsAlive)
            {
                _targets[count] = _players[i];
                _targetSlots[count++] = i;
            }
        }

        return count;
    }

    /// <summary>
    /// A projectile explodes at <paramref name="impact"/>: the body it hit, if any, takes its direct damage and is
    /// thrown along its flight; everyone else alive in its splash with no wall between takes the splash by how near
    /// they stand and is thrown away from it, its shooter by their own shares. One hit per victim, credited to the
    /// shooter for the weapon that fired it, wherever they are now.
    /// </summary>
    private void ExplodeProjectile(in Projectile projectile, int directSlot, Vector3 impact)
    {
        var stats = WeaponCatalog.Stats(projectile.Weapon);
        var ownerSlot = projectile.OwnerSlot;
        var center = impact - projectile.Direction * BlastStandOff;
        Broadcast(new ProjectileEvent(ProjectileEventKind.Exploded, projectile, impact));
        Array.Clear(_attackDamage);
        Array.Clear(_blastPush);
        for (var i = 0; i < _slots.Length; i++)
        {
            var victim = _players[i];
            if (!_slots[i].IsPlaying || !victim.IsAlive)
            {
                continue;
            }

            if (i == directSlot)
            {
                AddDamage(i, stats.DirectDamage, BodyPart.Chest);
                _blastPush[i] = projectile.Direction * stats.BlastKnockback;
                continue;
            }

            if (!Blast.IsInRadius(center, stats.SplashRadius, victim) || Blast.IsShielded(_world, center, victim))
            {
                continue;
            }

            var own = i == ownerSlot;
            var falloff = Blast.Falloff(center, stats.SplashRadius, victim);
            var damage = (int)MathF.Round(stats.SplashDamage * falloff * (own ? stats.SelfDamageScale : 1f));
            AddDamage(i, damage, BodyPart.Chest);
            var push = stats.BlastKnockback * falloff * (own ? stats.SelfKnockbackScale : 1f);
            _blastPush[i] = Blast.Knockback(center, victim, push);
        }

        DealAttackDamage(ownerSlot, projectile.Weapon, AttackKind.Blast, center);
        for (var i = 0; i < _slots.Length; i++)
        {
            Blast.Push(ref _players[i], _blastPush[i]);
        }
    }

    /// <summary>Projectiles of a player who left are gone without exploding: the slot will hold someone else.</summary>
    private void VanishProjectilesOf(int slotIndex)
    {
        for (var i = 0; i < ProjectilePool.Capacity; i++)
        {
            if (_projectiles.IsActive(i) && _projectiles[i].OwnerSlot == slotIndex)
            {
                var at = ProjectileFlight.Position(_projectiles[i], CurrentTick);
                Broadcast(new ProjectileEvent(ProjectileEventKind.Vanished, _projectiles[i], at));
                _projectiles.Remove(i);
            }
        }
    }

    /// <summary>
    /// Living players with a weapon lying in reach take it in hand, in slot order, one each: on touch when they carry
    /// none of its slot, else with a press of the use key. After attacks, so this tick's shots were judged with the
    /// weapon they were fired from.
    /// </summary>
    private void PickUpWeapons()
    {
        for (var p = 0; p < _pickups.Length; p++)
        {
            for (var i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].IsPlaying)
                {
                    continue;
                }

                var ready = _pickupReadyTicks[p];
                if (PickupRules.TakesOnTouch(_players[i], _pickups[p], ready, CurrentTick)
                    || (_usePressed[i] && PickupRules.CanPickUp(_players[i], _pickups[p], ready, CurrentTick)))
                {
                    var heldBefore = _players[i].Weapon;
                    _pickupReadyTicks[p] = PickupRules.PickUp(ref _players[i], _pickups[p], CurrentTick);
                    _slots[i].PickedUp(_players[i], heldBefore);
                    _usePressed[i] = false;
                    break;
                }
            }
        }
    }

    /// <summary>Bit i set: pickup i lies on the map now.</summary>
    private uint PickupsOnMap()
    {
        var mask = 0u;
        for (var i = 0; i < _pickups.Length; i++)
        {
            mask |= PickupRules.IsReady(_pickupReadyTicks[i], CurrentTick) ? 1u << i : 0u;
        }

        return mask;
    }

    /// <summary>The kill heals of this tick, to killers still alive after it: a trade kills both.</summary>
    private void HealKillers()
    {
        for (var i = 0; i < _killHeals.Length; i++)
        {
            DamageRules.Heal(ref _players[i], _killHeals[i]);
            _killHeals[i] = 0;
        }
    }

    private void Score(int killerSlot, int victimSlot)
    {
        var damagedBy = _slots[victimSlot].DamagedBy;
        _slots[victimSlot].Deaths++;
        if (killerSlot == victimSlot)
        {
            BroadcastScoreboard();
            return;
        }

        _slots[killerSlot].Kills++;
        _killHeals[killerSlot] += WeaponSettings.KillHeal;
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
        var pickupsOnMap = PickupsOnMap();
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
                _snapshotPlayers.AsSpan(0, count), _snapshotSlots.AsSpan(0, count), _players[i].EntityId,
                pickupsOnMap, _pickups.Length);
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
        Send(peerId, writer, CombatEventMessage.ChannelFor(combatEvent.Kind));
    }

    private void Broadcast(in CombatEvent combatEvent)
    {
        BroadcastExcept(-1, combatEvent);
    }

    private void BroadcastExcept(int skippedPeerId, in CombatEvent combatEvent)
    {
        var writer = new BitWriter(_sendBuffer);
        CombatEventMessage.Write(ref writer, combatEvent);
        BroadcastExcept(skippedPeerId, writer, CombatEventMessage.ChannelFor(combatEvent.Kind));
    }

    private void Send(int peerId, in ProjectileEvent projectileEvent)
    {
        var writer = new BitWriter(_sendBuffer);
        ProjectileMessage.Write(ref writer, projectileEvent);
        Send(peerId, writer);
    }

    private void Broadcast(in ProjectileEvent projectileEvent)
    {
        var writer = new BitWriter(_sendBuffer);
        ProjectileMessage.Write(ref writer, projectileEvent);
        BroadcastExcept(-1, writer);
    }

    private void BroadcastExcept(int skippedPeerId, BitWriter writer, Channel channel = Channel.Reliable)
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].IsPlaying && _slots[i].PeerId != skippedPeerId)
            {
                Send(_slots[i].PeerId, writer, channel);
            }
        }
    }

    private void Send(int peerId, BitWriter writer, Channel channel = Channel.Reliable)
    {
        _transport.Send(peerId, channel, _sendBuffer.AsSpan(0, writer.BytesWritten));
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
