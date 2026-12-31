using Game.Audio;
using Game.Combat;
using Game.Combat.Projectiles;
using Game.Combat.Scores;
using Game.Combat.Weapons;
using Game.Movement;
using Game.Net.Messages;
using Game.Net.Protocol;
using Game.Net.Transport;
using Game.Physics;
using Game.Players;
using Game.Simulation;

using System;

using Godot;

namespace Game.Client;

/// <summary>
/// The client side of a match: sends inputs, predicts the own player (moving and the weapon) and
/// corrects it to the server, keeps snapshots for drawing other players, and queues combat events.
/// Allocation-free after construction, except for player names on joining.
/// </summary>
public sealed class ClientSession
{
    /// <summary>Two seconds of history: replay covers a round trip plus the input slack.</summary>
    private const int HistoryCapacity = SimulationRate.TicksPerSecond * 2;

    /// <summary>Predictions closer than this to the server count as equal.</summary>
    private const float CorrectionThreshold = 0.001f;

    private const int EventCapacity = 32;

    /// <summary>
    /// Every projectile in flight can launch and end before the queue is read: Welcome sends a Launched for each, and
    /// nothing reads the queue while the map loads. A full queue drops the oldest event, a rocket never drawn.
    /// </summary>
    private const int ProjectileEventCapacity = ProjectilePool.Capacity * 2;

    private readonly ITransport _transport;
    private readonly double _startedSeconds;
    private readonly ITimeSource _time;
    private readonly IPhysicsWorld _world;
    private readonly FixedTickLoop _loop = new();
    private readonly ClockSync _clock = new();
    private readonly SnapshotHistory _snapshots = new();
    private readonly TickBuffer<PlayerInput> _inputs = new(HistoryCapacity);
    private readonly TickBuffer<PlayerState> _states = new(HistoryCapacity);
    private readonly PlayerInput[] _outgoingInputs = new PlayerInput[InputMessage.MaxInputs];
    private readonly PlayerState[] _receivedPlayers = new PlayerState[MatchLimits.MaxPlayers];
    private readonly PlayerState[] _others = new PlayerState[MatchLimits.MaxPlayers];
    private readonly PlayerHull[] _otherHulls = new PlayerHull[MatchLimits.MaxPlayers];
    private readonly PlayerRoster _roster = new();
    private readonly ScoreRow[] _scores = new ScoreRow[MatchLimits.MaxPlayers];
    private int _scoreCount;
    private readonly string _playerName;
    private readonly uint _tuningHash = Tuning.Hash();
    private readonly byte[] _receiveBuffer = new byte[PacketLimits.MaxPacketBytes];
    private readonly byte[] _sendBuffer = new byte[PacketLimits.MaxPacketBytes];
    private int _serverPeerId;
    private PlayerState _predicted;
    private PlayerState _previousPredicted;
    private int _otherHullCount;

    /// <summary>When the input being sampled was looked at, others were drawn at this time, in ticks.</summary>
    private double _seenDrawTime = double.NaN;

    /// <summary>Real time when the packets now being read arrived.</summary>
    private double _arrivedSeconds;

    /// <summary>Real time when the newest snapshot arrived.</summary>
    private double _snapshotArrivedSeconds;

    /// <param name="time">Real time, for the ping only; the simulation never reads it.</param>
    /// <summary>How long a connection waits for the server's welcome before it gives up, in seconds.</summary>
    public const double ConnectTimeoutSeconds = 10.0;

    public ClientSession(
        ITransport transport,
        ITimeSource time,
        IPhysicsWorld world,
        string playerName,
        BodyId body = BodyId.Male)
    {
        _transport = transport;
        _time = time;
        _world = world;
        _playerName = PlayerName.Sanitize(playerName);
        Body = body;
        _startedSeconds = time.NowSeconds;
    }

    /// <summary>The body this player asked to play as; the server keeps it for the match.</summary>
    public BodyId Body { get; }

    public ClientState State { get; private set; }

    public RejectReason RejectReason { get; private set; }

    /// <summary>
    /// Disconnected because no welcome came within <see cref="ConnectTimeoutSeconds"/>: the server is unreachable or
    /// does not answer.
    /// </summary>
    public bool TimedOut { get; private set; }

    /// <summary>Seconds left before a connection still waiting for its welcome gives up.</summary>
    public double ConnectSecondsLeft =>
        Math.Max(0.0, ConnectTimeoutSeconds - (_time.NowSeconds - _startedSeconds));

    public int OwnEntityId { get; private set; }

    public long CurrentTick { get; private set; }

    public uint MatchSeed { get; private set; }

    /// <summary>The map's weapon pickups lying there as of the newest snapshot: bit i for pickup i.</summary>
    public uint PickupsOnMap { get; private set; }

    /// <summary>The map the server plays, from the welcome; empty before it.</summary>
    public string MapName { get; private set; } = string.Empty;

    /// <summary>Times the prediction disagreed with the server and was replayed.</summary>
    public int Corrections { get; private set; }

    /// <summary>The own player after the newest predicted tick.</summary>
    public PlayerState PredictedState => _predicted;

    /// <summary>Server-side input slack in the newest snapshot, or the unknown marker.</summary>
    public int LastInputSlack { get; private set; } = SnapshotMessage.UnknownSlack;

    /// <summary>Newest server tick seen in a snapshot.</summary>
    public long NewestServerTick => _snapshots.NewestTick;

    /// <summary>How far behind the newest snapshot other players are drawn, in ticks.</summary>
    public double InterpolationDelayTicks =>
        _snapshots.NewestTick == long.MinValue ? 0 : _snapshots.NewestTick - _snapshots.RenderTick;

    public double ClockTimeScale => _clock.TimeScale;

    public NetworkStats Stats { get; } = new();

    /// <summary>Hits, kills and spawns from the server, oldest first.</summary>
    public EventQueue<CombatEvent> Events { get; } = new(EventCapacity);

    /// <summary>Attacks the own player made in predicted ticks, for effects drawn at once. Never replayed.</summary>
    public EventQueue<OwnAttack> OwnAttacks { get; } = new(EventCapacity);

    /// <summary>Projectiles launched, exploded and gone, as the server tells, oldest first.</summary>
    public EventQueue<ProjectileEvent> ProjectileEvents { get; } = new(ProjectileEventCapacity);

    /// <summary>
    /// The server time, in ticks, other players are drawn at now; projectiles are drawn at it too, the own ones
    /// included, so they meet the bodies on screen where the server's meet them (<see cref="ProjectileFlight"/>).
    /// </summary>
    public double OthersDrawTime =>
        _snapshots.NewestTick == long.MinValue ? CurrentTick : _snapshots.DrawTime(_loop.TickFraction);

    /// <summary>Whether the predicted own player stands on walkable ground. Runs a physics query.</summary>
    public bool IsOwnPlayerOnGround() =>
        PlayerMovement.TryFindGround(Scene(), _predicted.Stance, _predicted.Position, _predicted.Velocity, out _);

    /// <summary>Everyone's score as the server last sent it, in no order.</summary>
    public ReadOnlySpan<ScoreRow> Scores => _scores.AsSpan(0, _scoreCount);

    /// <summary>Goes up with every scoreboard from the server: redraw when it changes.</summary>
    public int ScoreboardVersion { get; private set; }

    /// <summary>A player's name, once the server has sent it.</summary>
    public string? GetPlayerName(int entityId) => _roster.TryFind(entityId, out var info) ? info.Name : null;

    /// <summary>What the server said about a player when they joined.</summary>
    public bool TryGetPlayer(int entityId, out PlayerInfo info) => _roster.TryFind(entityId, out info);

    /// <summary>The scream <paramref name="entityId"/> dies with; the first voice while they are unknown.</summary>
    public SoundId DeathVoiceOf(int entityId) =>
        DeathVoices.At(TryGetPlayer(entityId, out var info) ? info.DeathVoice : 0);

    /// <summary>
    /// The color <paramref name="entityId"/>'s body is drawn in; the first color while they are unknown.
    /// </summary>
    public Color ColorOf(int entityId) => PlayerColors.At(TryGetPlayer(entityId, out var info) ? info.Color : 0);

    /// <summary>
    /// Receives, then runs as many ticks as the elapsed time asks for, each with this input, and puts what
    /// they sent on the wire.
    /// </summary>
    public void Update(double elapsedSeconds, in PlayerInput input)
    {
        Run(elapsedSeconds, input);
        _transport.Flush();
    }

    private void Run(double elapsedSeconds, in PlayerInput input)
    {
        // What the player looked at while making this input: the frame drawn before this update.
        _seenDrawTime = _snapshots.NewestTick == long.MinValue ? double.NaN : _snapshots.DrawTime(_loop.TickFraction);
        ReceiveAll();
        if (State == ClientState.Connecting && _time.NowSeconds - _startedSeconds > ConnectTimeoutSeconds)
        {
            TimedOut = true;
            State = ClientState.Disconnected;
            return;
        }

        if (State == ClientState.Loading)
        {
            // The server's clock runs on while the map loads: keep up, so the first inputs are not late.
            CurrentTick += _loop.Advance(elapsedSeconds);
            return;
        }

        if (State != ClientState.Playing)
        {
            return;
        }

        CollectOtherHulls();
        _loop.TimeScale = _clock.TimeScale;
        var ticks = _loop.Advance(elapsedSeconds);
        for (var i = 0; i < ticks; i++)
        {
            Tick(input);
        }
    }

    /// <summary>The own player for drawing, between the last two ticks.</summary>
    public PlayerState GetDrawnOwnState()
    {
        return PlayerInterpolation.Lerp(_previousPredicted, _predicted, _loop.TickFraction);
    }

    /// <summary>Other players for drawing, interpolated between snapshots; returns the count.</summary>
    public int GetDrawnOtherPlayers(Span<PlayerState> output)
    {
        return _snapshots.Interpolate(_loop.TickFraction, OwnEntityId, output);
    }

    private void Tick(in PlayerInput sample)
    {
        CurrentTick++;
        _clock.OnTick();
        _snapshots.OnTick();
        Stats.OnTick();

        var input = sample.WithTick(CurrentTick).WithViewDelay(ViewDelay(CurrentTick));
        _inputs.Set(CurrentTick, input);
        _previousPredicted = _predicted;
        var attack = PlayerSimulation.Step(ref _predicted, input, Scene());
        if (attack != AttackKind.None)
        {
            var projectile = attack == AttackKind.Shot && WeaponCatalog.Stats(_predicted.Weapon).FiresProjectiles
                ? ProjectileFlight.Launch(0, 0, _predicted, input.WithYaw(_predicted.Yaw))
                : default;
            OwnAttacks.Enqueue(
                new OwnAttack(attack, CurrentTick, _predicted.ShotSpread, _predicted.Scoped, projectile));
        }

        _states.Set(CurrentTick, _predicted);
        SendInputs();
    }

    private ushort ViewDelay(long tick)
    {
        if (double.IsNaN(_seenDrawTime))
        {
            return 0;
        }

        var steps = Math.Round((tick - _seenDrawTime) * PlayerInput.ViewDelayStepsPerTick);
        return (ushort)Math.Clamp(steps, 0, ushort.MaxValue);
    }

    /// <summary>
    /// The own player collides with others where they are drawn: in the past, so bumps may be corrected.
    /// </summary>
    private void CollectOtherHulls()
    {
        var count = _snapshots.Interpolate(_loop.TickFraction, OwnEntityId, _others);
        _otherHullCount = 0;
        for (var i = 0; i < count; i++)
        {
            if (_others[i].IsAlive)
            {
                _otherHulls[_otherHullCount++] = PlayerHull.Of(_others[i]);
            }
        }
    }

    private CollisionScene Scene() => new(_world, _otherHulls.AsSpan(0, _otherHullCount), OwnEntityId);

    private void SendInputs()
    {
        var count = 0;
        while (count < InputMessage.MaxInputs && _inputs.TryGet(CurrentTick - count, out var input))
        {
            _outgoingInputs[count++] = input;
        }

        var now = _time.NowSeconds;
        var held = _snapshots.NewestTick == long.MinValue ? double.NaN : now - _snapshotArrivedSeconds;
        var writer = new BitWriter(_sendBuffer);
        InputMessage.Write(ref writer, _outgoingInputs.AsSpan(0, count), _snapshots.NewestTick, held);
        _transport.Send(_serverPeerId, Channel.Unreliable, _sendBuffer.AsSpan(0, writer.BytesWritten));
        Stats.OnInputSent(CurrentTick, now);
    }

    private void ReceiveAll()
    {
        _transport.Poll();
        _arrivedSeconds = _time.NowSeconds;
        while (_transport.TryReceive(_receiveBuffer, out var packet))
        {
            if (packet.Kind == TransportEventKind.Connected)
            {
                _serverPeerId = packet.PeerId;
                SendHello();
            }
            else if (packet.Kind == TransportEventKind.Disconnected)
            {
                State = State == ClientState.Rejected ? ClientState.Rejected : ClientState.Disconnected;
            }
            else
            {
                HandleData(_receiveBuffer.AsSpan(0, packet.Length));
            }
        }
    }

    private void SendHello()
    {
        var writer = new BitWriter(_sendBuffer);
        HelloMessage.Write(ref writer, ProtocolVersion.Current, _tuningHash, _playerName, Body);
        _transport.Send(_serverPeerId, Channel.Reliable, _sendBuffer.AsSpan(0, writer.BytesWritten));
    }

    private void HandleData(ReadOnlySpan<byte> data)
    {
        var reader = new BitReader(data);
        if (!MessageHeader.TryRead(ref reader, out var type))
        {
            return;
        }

        if (type == MessageType.Welcome)
        {
            HandleWelcome(ref reader);
        }
        else if (type == MessageType.Rejected && RejectedMessage.TryRead(ref reader, out var reason))
        {
            State = ClientState.Rejected;
            RejectReason = reason;
        }
        else if (type == MessageType.Snapshot && State == ClientState.Playing)
        {
            HandleSnapshot(ref reader);
        }
        else if (type == MessageType.CombatEvent && CombatEventMessage.TryRead(ref reader, out var combatEvent))
        {
            Events.Enqueue(combatEvent);
        }
        else if (type == MessageType.Projectile && ProjectileMessage.TryRead(ref reader, out var projectileEvent))
        {
            ProjectileEvents.Enqueue(projectileEvent);
        }
        else if (type == MessageType.PlayerInfo
            && PlayerInfoMessage.TryRead(ref reader, out var slot, out var info))
        {
            _roster.Set(slot, info);
        }
        else if (type == MessageType.Scoreboard && ScoreboardMessage.TryRead(ref reader, _scores, out var count))
        {
            _scoreCount = count;
            ScoreboardVersion++;
        }
    }

    private void HandleWelcome(ref BitReader reader)
    {
        if (State != ClientState.Connecting
            || !WelcomeMessage.TryRead(ref reader, out var entityId, out var serverTick, out var seed, out var map))
        {
            return;
        }

        State = ClientState.Loading;
        OwnEntityId = entityId;
        MatchSeed = seed;
        MapName = map;
        CurrentTick = serverTick + ClockSync.TargetSlackTicks;
    }

    /// <summary>The map is loaded and physics sees it: predict and draw from now on.</summary>
    public void StartPlaying()
    {
        if (State == ClientState.Loading)
        {
            State = ClientState.Playing;
        }
    }

    private void HandleSnapshot(ref BitReader reader)
    {
        if (!SnapshotMessage.TryRead(
                ref reader, _roster, out var serverTick, out var slack, out var inputHeld, _receivedPlayers,
                out var count, out var pickupsOnMap)
            || serverTick <= _snapshots.NewestTick)
        {
            return;
        }

        PickupsOnMap = pickupsOnMap;

        _snapshots.Add(serverTick, _receivedPlayers.AsSpan(0, count));
        LastInputSlack = slack;
        _snapshotArrivedSeconds = _arrivedSeconds;
        Stats.OnSnapshot(serverTick, slack, inputHeld, _arrivedSeconds);
        for (var i = 0; i < count; i++)
        {
            if (_receivedPlayers[i].EntityId == OwnEntityId)
            {
                Reconcile(serverTick, _receivedPlayers[i]);
            }
        }

        if (slack != SnapshotMessage.UnknownSlack)
        {
            JumpTick(_clock.OnSlack(slack));
        }
    }

    /// <summary>Compares the prediction for the snapshot tick; on a mismatch replays newer inputs from it.</summary>
    private void Reconcile(long serverTick, in PlayerState server)
    {
        // Health and the respawn time are the server's alone: taken as they come, never predicted.
        _predicted.Health = server.Health;
        _predicted.RespawnTick = server.RespawnTick;
        if (_states.TryGet(serverTick, out var predicted) && IsClose(predicted, server))
        {
            return;
        }

        Corrections++;
        var state = server;
        _states.Set(serverTick, state);
        var input = default(PlayerInput);
        var previous = state;
        for (var tick = serverTick + 1; tick <= CurrentTick; tick++)
        {
            // A missing input is repeated, as the server does.
            if (_inputs.TryGet(tick, out var stored))
            {
                input = stored;
            }

            previous = state;
            PlayerSimulation.Step(ref state, input.WithTick(tick), Scene());
            _states.Set(tick, state);
        }

        Stats.OnCorrection(_predicted.Position.DistanceTo(state.Position));
        _previousPredicted = previous;
        _predicted = state;
    }

    private void JumpTick(int ticks)
    {
        if (ticks == 0)
        {
            return;
        }

        CurrentTick += ticks;
        Stats.OnClockJump();
        _inputs.Clear();
        _states.Clear();
    }

    private static bool IsClose(in PlayerState a, in PlayerState b)
    {
        var limit = CorrectionThreshold * CorrectionThreshold;
        return a.Position.DistanceSquaredTo(b.Position) <= limit
            && a.Velocity.DistanceSquaredTo(b.Velocity) <= limit
            && a.HeldButtons == b.HeldButtons
            && a.Stance == b.Stance
            && a.SlideReadyTick == b.SlideReadyTick
            && a.SlideEasyUntilTick == b.SlideEasyUntilTick
            && a.CrouchOwedUntilTick == b.CrouchOwedUntilTick
            && a.LifeState == b.LifeState
            && a.SpawnSerial == b.SpawnSerial
            && a.Weapon == b.Weapon
            && a.Ammo == b.Ammo
            && a.NextAttackTick == b.NextAttackTick
            && a.ReloadEndTick == b.ReloadEndTick
            && a.ScopeTicks == b.ScopeTicks
            && a.BloomMilliDegrees == b.BloomMilliDegrees
            && a.OnGround == b.OnGround
            && a.SkillReadyTick == b.SkillReadyTick
            && a.StrikeReadyTick == b.StrikeReadyTick
            && a.HasHolstered == b.HasHolstered
            && a.HolsteredWeapon == b.HolsteredWeapon
            && a.HolsteredAmmo == b.HolsteredAmmo
            && a.HolsteredSkillReadyTick == b.HolsteredSkillReadyTick;
    }
}
