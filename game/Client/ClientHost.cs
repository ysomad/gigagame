using Game.Assets;
using Game.Audio;
using Game.Client.FirstPerson;
using Game.Combat;
using Game.Combat.Weapons;
using Game.Maps;
using Game.Movement;
using Game.Net.Messages;
using Game.Physics;
using Game.Settings;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.UI;

using System;
using System.Globalization;

using Godot;

namespace Game.Client;

/// <summary>
/// Drives one connection's client session and draws it: the first-person camera and weapon, the own
/// body under the camera and its shadow, other players and their shots, own shot effects at once, and
/// hits, kills and spawns only when the server says so. The map is loaded by <see cref="Main"/>, shared
/// with the physics world.
/// </summary>
public partial class ClientHost : Node3D
{
    /// <summary>How fast the sights come up and go down: most of the way in about a tenth of a second.</summary>
    private const float ScopePerSecond = 22f;

    /// <summary>The dot hides once the sights are this far up.</summary>
    private const float ScopeDotHidden = 0.6f;

    /// <summary>The eye drops fast, so a crouch answers at once, and rises a little slower.</summary>
    private const float EyeDropPerSecond = 20f;

    private const float EyeRisePerSecond = 12f;

    /// <summary>The camera leans this far left while sliding, in radians (about 3 degrees).</summary>
    private const float SlideRoll = 0.05f;

    private const float RollSmoothingPerSecond = 10f;
    private const float DeadEyeHeight = 0.3f;
    private const float LandingSpeed = 4f;

    /// <summary>Steps while crouching or crawling are this much quieter, in decibels.</summary>
    private const float QuietStepVolumeDb = -12f;

    /// <summary>The warm-up lasts at least this many frames and seconds: longer than the muzzle flash.</summary>
    private const int WarmUpFrames = 3;
    private const float WarmUpSeconds = 0.1f;
    private const float WarmUpDistance = 3f;
    private const float WarmUpSpacing = 1f;

    /// <summary>
    /// The own hips sit this far behind the eye looking level, and <see cref="HipsBehindEyeLookingDown"/>
    /// looking straight down, so looking down shows legs and feet ahead of the view, not under it. The hips,
    /// not the feet: a crouch clip pushes the hips back, which would hide the legs under the camera. Their
    /// shadow stays where the player is.
    /// </summary>
    private const float HipsBehindEye = 0.25f;

    private const float HipsBehindEyeLookingDown = 0.55f;

    /// <summary>
    /// Sliding or crawling the clip lies the body back and throws the legs forward: the hips go this much
    /// further back, so the legs lie ahead of the view, not through the camera.
    /// </summary>
    private const float HipsFurtherBehindLow = 0.35f;

    private readonly ClientSession _session;
    private readonly GodotPhysicsWorld _world;
    private readonly MapHost _maps;
    private readonly GameSettings _settings;
    private readonly Action<string> _ended;
    private readonly InputReader _input;
    private readonly PlayerAvatar[] _avatars = new PlayerAvatar[MatchLimits.MaxPlayers - 1];
    private readonly PlayerState[] _others = new PlayerState[MatchLimits.MaxPlayers];

    /// <summary>Per shown other: whose state the slot held last frame and whether they slid then.</summary>
    private readonly int[] _otherSlotEntity = new int[MatchLimits.MaxPlayers];
    private readonly bool[] _otherWasSliding = new bool[MatchLimits.MaxPlayers];
    private int _othersShown;
    private readonly Camera3D _camera = new();
    private readonly Viewmodel _viewmodel = GD.Load<PackedScene>(Viewmodel.Scene).Instantiate<Viewmodel>();
    private readonly PlayerAvatar _ownBody = new(CharacterView.OwnBody);
    private readonly PlayerAvatar _ownShadow = new(CharacterView.OwnShadow);
    private readonly ShotEffects _effects = new();
    private readonly SoundPlayer _sounds = new();
    private readonly Crosshair _crosshair = new();
    private readonly Hud _hud = new();
    private readonly SettingsMenu _menu;
    private readonly Scoreboard _scoreboard;
    private readonly ColorRect _cover = new() { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
    private ClientState _lastState;
    private bool _wasPlaying;
    private double _secondsSinceReport;
    private float _eyeHeight = MovementSettings.EyeHeight;

    /// <summary>0 at the hip, 1 with the sights up; follows the own Scoped state smoothly.</summary>
    private float _scope;
    private float _slideRoll;
    private byte _faceSpawnSerial;
    private bool _wasOnGround = true;
    private bool _wasSliding;
    private float _fallSpeed;
    private bool _wasReloading;
    private int _warmUpFrames;
    private float _warmUpSeconds;

    /// <summary><paramref name="ended"/> gets why the connection ended, or empty when the player left.</summary>
    public ClientHost(
        ClientSession session,
        GodotPhysicsWorld world,
        MapHost maps,
        GameSettings settings,
        Action<string> ended)
    {
        _session = session;
        _world = world;
        _maps = maps;
        _settings = settings;
        _ended = ended;
        _input = new InputReader(settings);
        _menu = new SettingsMenu(settings, () => _ended(string.Empty));
        _scoreboard = new Scoreboard(NameOf, _session.ColorOf);
    }

    public override void _Ready()
    {
        AddChild(_input);
        AddChild(_camera);
        _viewmodel.Body = _session.Body;
        _camera.AddChild(_viewmodel);

        // The FOV setting is horizontal, as in other arena shooters; Godot's default is vertical, which made
        // 90 about 120 wide on 16:9 and everything look small and far.
        _camera.KeepAspect = Camera3D.KeepAspectEnum.Width;
        _camera.Current = true;
        AddChild(_effects);
        AddChild(_sounds);
        AddChild(_ownBody);
        AddChild(_ownShadow);
        for (var i = 0; i < _avatars.Length; i++)
        {
            _avatars[i] = new PlayerAvatar();
            AddChild(_avatars[i]);
        }

        var ui = new CanvasLayer();
        AddChild(ui);
        ui.AddChild(_crosshair);
        ui.AddChild(_hud);
        ui.AddChild(_scoreboard);
        ui.AddChild(_menu);
        var cover = new CanvasLayer { Layer = ui.Layer + 1 };
        AddChild(cover);
        cover.AddChild(_cover);
        _cover.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _menu.Changed += ApplySettings;
        ApplySettings();
    }

    public override void _Process(double delta)
    {
        var predicted = _session.PredictedState;
        _input.LimitYaw(PlayerMovement.LimitYaw(predicted, YawAngle.FromRadians(_input.YawRadians)));
        _session.Update(delta, _input.Read());
        if (HandleStateChange() || LoadMap() || _session.State != ClientState.Playing)
        {
            _scoreboard.Visible = false;
            return;
        }

        var own = _session.GetDrawnOwnState();
        FaceNewSpawn(own);
        PlaceCamera(own, (float)delta);
        Scope(own, (float)delta);
        var onGround = own.IsAlive && _session.IsOwnPlayerOnGround();
        ShowOwnBody(own);
        var look = new Vector2(_input.PitchRadians, _input.YawRadians);
        _viewmodel.Show(
            own, _session.CurrentTick, onGround, look, _scope, _session.ColorOf(own.EntityId), (float)delta);
        if (!WarmUp((float)delta))
        {
            DrawOthers();
        }

        PlayOwnAttacks();
        PlayWeaponSounds(own);
        HandleEvents();
        PlayMovementSounds(_session.PredictedState, onGround);
        _hud.Show(own, RespawnSeconds(own), PlayerMovement.SlideCooldownLeft(own, _session.CurrentTick));
        _hud.ShowStats(
            _settings.ShowFps, _settings.ShowPing, _session.Stats.PingMilliseconds,
            _session.Stats.SnapshotLossPercent, delta);
        _scoreboard.Refresh(
            Input.IsPhysicalKeyPressed(Key.Tab) && !_menu.Visible, _session.Scores, _session.ScoreboardVersion,
            _session.OwnEntityId);
        LogStatsEverySecond(delta);
    }

    /// <summary>
    /// Glides the view between the set field of view and the scoped one, turning the mouse slower in step
    /// so aim moves as far on screen; the dot hides once the sights are up.
    /// </summary>
    private void Scope(in PlayerState own, float delta)
    {
        var rate = 1f - Mathf.Exp(-ScopePerSecond * delta);
        _scope = Mathf.Lerp(_scope, own.Scoped ? 1f : 0f, rate);
        var halfWidth = Mathf.Tan(Mathf.DegToRad(_settings.Fov) / 2f);
        var zoom = Mathf.Lerp(1f, WeaponCatalog.Stats(own.Weapon).ScopeZoom, _scope);
        _camera.Fov = Mathf.RadToDeg(2f * Mathf.Atan(halfWidth / zoom));
        _input.LookScale = 1f / zoom;
        _crosshair.ShowDot(_scope < ScopeDotHidden);
    }

    private void ApplySettings()
    {
        _camera.Fov = _settings.Fov;
        ViewmodelMaterial.SetFov(_settings.Graphics.ViewmodelFov);
    }

    /// <summary>
    /// The own body (torso and legs) plays the clips others see, set further back while low; the shadow is the
    /// whole body, where the player is.
    /// </summary>
    private void ShowOwnBody(in PlayerState own)
    {
        var color = _session.ColorOf(own.EntityId);
        _ownShadow.Show(own, color);
        var down = Mathf.Clamp(-_input.PitchRadians / PitchAngle.ToRadians(PitchAngle.MaxDown), 0f, 1f);
        var behind = Mathf.Lerp(HipsBehindEye, HipsBehindEyeLookingDown, down);
        if (MovementSettings.IsLow(own.Stance))
        {
            behind += HipsFurtherBehindLow;
        }

        var yaw = YawAngle.ToRadians(own.Yaw);
        var body = own;
        body.Position += new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * behind - _ownBody.HipsOffset;
        _ownBody.Show(body, color);
    }

    /// <summary>
    /// While loading: loads the server's map and starts playing once physics sees it. True when done.
    /// </summary>
    private bool LoadMap()
    {
        if (_session.State != ClientState.Loading)
        {
            return false;
        }

        var map = _session.MapName;
        if (!MapList.Exists(map))
        {
            GD.Print("the server plays map ", map, ", which this game does not have");
            _ended(Texts.MapMissing);
            return true;
        }

        _maps.Load(map);
        if (_maps.IsReady(map))
        {
            _session.StartPlaying();
            ApplySettings();
            // The map came after the settings were first applied: its lights and environment need them too.
            _settings.ApplyGraphics(GetTree().Root);
        }

        return false;
    }

    /// <summary>True when the connection has ended and this host is done.</summary>
    private bool HandleStateChange()
    {
        var state = _session.State;
        if (state == _lastState)
        {
            return false;
        }

        _lastState = state;
        GD.Print("client ", state, state == ClientState.Rejected ? $" ({_session.RejectReason})" : "");
        _wasPlaying |= state == ClientState.Playing;
        if (state == ClientState.Rejected)
        {
            _ended(Texts.Rejected(_session.RejectReason));
            return true;
        }

        if (state == ClientState.Disconnected)
        {
            _ended(_wasPlaying ? Texts.ConnectionLost : Texts.CouldNotConnect);
            return true;
        }

        return false;
    }

    /// <summary>A new life starts looking where its spawn faces.</summary>
    private void FaceNewSpawn(in PlayerState own)
    {
        if (own.SpawnSerial == _faceSpawnSerial || !own.IsAlive)
        {
            return;
        }

        _faceSpawnSerial = own.SpawnSerial;
        _input.FaceYaw(YawAngle.ToRadians(own.Yaw));
        _eyeHeight = MovementSettings.EyeHeight;
        _slideRoll = 0f;
    }

    /// <summary>
    /// The eye glides to the stance's height and leans a little while sliding; dead, it drops to the floor
    /// and tilts.
    /// </summary>
    private void PlaceCamera(in PlayerState own, float delta)
    {
        var target = own.IsAlive ? MovementSettings.EyeHeightOf(own.Stance) : DeadEyeHeight;
        var rate = target < _eyeHeight ? EyeDropPerSecond : EyeRisePerSecond;
        _eyeHeight = Mathf.Lerp(_eyeHeight, target, 1f - Mathf.Exp(-rate * delta));
        _camera.Position = own.Position + new Vector3(0f, _eyeHeight, 0f);
        var slideRoll = own.Stance == Stance.Sliding ? SlideRoll : 0f;
        _slideRoll = Mathf.Lerp(_slideRoll, slideRoll, 1f - Mathf.Exp(-RollSmoothingPerSecond * delta));
        var roll = own.IsAlive ? _slideRoll : 0.5f;
        _camera.Rotation = new Vector3(_input.PitchRadians, _input.YawRadians, roll);
    }

    /// <summary>
    /// The first frames after joining draw, under a black cover, what only a fight shows: another player
    /// with both weapons, and the own shot's flash and tracer. The GPU builds their pipelines now; built
    /// in a fight, they froze the game for up to a tenth of a second. False once done.
    /// </summary>
    private bool WarmUp(float delta)
    {
        if (!_cover.Visible)
        {
            return false;
        }

        _warmUpFrames++;
        _warmUpSeconds += delta;
        _cover.Visible = _warmUpFrames <= WarmUpFrames || _warmUpSeconds <= WarmUpSeconds;
        if (!_cover.Visible)
        {
            return false;
        }

        var eye = _camera.GlobalPosition;
        var forward = -_camera.GlobalBasis.Z;
        var ahead = eye + forward * WarmUpDistance;
        // One of each body, side by side.
        var feet = ahead - new Vector3(0f, MovementSettings.EyeHeight, 0f);
        var side = _camera.GlobalBasis.X * WarmUpSpacing;
        foreach (var body in Enum.GetValues<BodyId>())
        {
            _avatars[(int)body].WarmUp(feet + side * (int)body, _input.YawRadians, body);
        }

        if (_warmUpFrames == 1)
        {
            _effects.Fire(eye + forward * 0.5f, ahead, WarmUpDistance * 2f);
        }

        return true;
    }

    private void DrawOthers()
    {
        var count = _session.GetDrawnOtherPlayers(_others);
        _othersShown = count;
        for (var i = 0; i < _avatars.Length; i++)
        {
            if (i < count)
            {
                ShowOther(i);
            }
            else
            {
                _avatars[i].Visible = false;
            }
        }
    }

    private void ShowOther(int index)
    {
        var avatar = _avatars[index];
        ref readonly var other = ref _others[index];
        avatar.Show(other, _session.ColorOf(other.EntityId));
        if (avatar.TookStep)
        {
            _sounds.PlayAt(SoundId.Footstep, other.Position, StepVolumeDb(other.Stance));
        }

        var sliding = other.Stance == Stance.Sliding;
        if (sliding && !_otherWasSliding[index] && _otherSlotEntity[index] == other.EntityId)
        {
            _sounds.PlayAt(SoundId.Slide, other.Position);
        }

        _otherSlotEntity[index] = other.EntityId;
        _otherWasSliding[index] = sliding;
    }

    private static float StepVolumeDb(Stance stance) => stance is Stance.Crouching or Stance.Crawling
        ? QuietStepVolumeDb
        : 0f;

    /// <summary>Predicted shots show at once: kick, flash, tracer and sound. Damage waits for the server.</summary>
    private void PlayOwnAttacks()
    {
        while (_session.OwnAttacks.TryDequeue(out var attack))
        {
            if (attack == AttackKind.Shot)
            {
                var weapon = WeaponCatalog.Of(_session.PredictedState.Weapon);
                _viewmodel.Kick();
                var muzzle = ViewmodelMaterial.SeenByMain(_camera, _viewmodel.Muzzle);
                _effects.Fire(muzzle, ShotEnd(weapon.Stats.Range), weapon.Stats.Range);
                _sounds.Play(weapon.ShotSound);
            }
        }
    }

    /// <summary>A sound as a reload starts.</summary>
    private void PlayWeaponSounds(in PlayerState own)
    {
        if (own.IsReloading && !_wasReloading)
        {
            _sounds.Play(WeaponCatalog.Of(own.Weapon).ReloadSound);
        }

        _wasReloading = own.IsReloading;
    }

    /// <summary>Where the own shot meets the map, for the tracer; players are judged on the server.</summary>
    private Vector3 ShotEnd(float range)
    {
        var eye = _camera.GlobalPosition;
        var direction = (-_camera.GlobalBasis.Z);
        var end = eye + direction * range;
        return _world.RayCast(eye, end, CollisionLayers.World, out var hit) ? hit.Position : end;
    }

    private void HandleEvents()
    {
        var ownId = _session.OwnEntityId;
        while (_session.Events.TryDequeue(out var combatEvent))
        {
            if (combatEvent.Kind == CombatEventKind.Hit)
            {
                OnHit(combatEvent, ownId);
            }
            else if (combatEvent.Kind == CombatEventKind.Killed)
            {
                _hud.AddKill(
                    KillFeedEntry.From(combatEvent, ownId),
                    NameOf(combatEvent.AttackerId),
                    _session.ColorOf(combatEvent.AttackerId),
                    NameOf(combatEvent.VictimId),
                    _session.ColorOf(combatEvent.VictimId));
                if (combatEvent.AttackerId == ownId && combatEvent.VictimId != ownId)
                {
                    _crosshair.ShowKill();
                }

                PlayAt(
                    combatEvent.VictimId == ownId,
                    _session.DeathVoiceOf(combatEvent.VictimId),
                    combatEvent.Position);
            }
            else if (combatEvent.Kind == CombatEventKind.Attacked)
            {
                OnOtherAttack(combatEvent);
            }
        }
    }

    /// <summary>
    /// Another player's shot: flash, tracer and sound from their drawn pistol to where the server says it
    /// stopped.
    /// </summary>
    private void OnOtherAttack(in CombatEvent attack)
    {
        if (attack.Attack != AttackKind.Shot)
        {
            return;
        }

        for (var i = 0; i < _othersShown && i < _avatars.Length; i++)
        {
            if (_others[i].EntityId == attack.AttackerId && _avatars[i].Visible)
            {
                var weapon = WeaponCatalog.Of(attack.Weapon);
                var muzzle = _avatars[i].Muzzle;
                _effects.Fire(muzzle, attack.Position, weapon.Stats.Range);
                _sounds.PlayAt(weapon.ShotSound, muzzle);
                return;
            }
        }
    }

    private void OnHit(in CombatEvent hit, int ownId)
    {
        if (hit.AttackerId == ownId)
        {
            _crosshair.ShowHit();
            _sounds.Play(SoundId.HitMarker);
        }

        if (hit.VictimId == ownId)
        {
            _crosshair.ShowDamage(ScreenAngleTo(hit.Position));
        }
    }

    /// <summary>Clockwise from straight ahead, as seen from above.</summary>
    private float ScreenAngleTo(Vector3 position)
    {
        var toSource = position - _camera.GlobalPosition;
        var worldAngle = Mathf.Atan2(-toSource.X, -toSource.Z);
        return Mathf.Wrap(_input.YawRadians - worldAngle, -Mathf.Pi, Mathf.Pi);
    }

    private void PlayAt(bool own, SoundId id, Vector3 position)
    {
        if (own)
        {
            _sounds.Play(id);
        }
        else
        {
            _sounds.PlayAt(id, position);
        }
    }

    private string NameOf(int entityId) => _session.GetPlayerName(entityId) ?? Texts.UnknownPlayer;

    /// <summary>
    /// Footsteps when a drawn foot of the own legs touches down (quieter crouched), a jump when leaving the
    /// ground upwards, a thud on landing, a scrape when a slide starts: on the same frames the legs change clip.
    /// </summary>
    private void PlayMovementSounds(in PlayerState own, bool onGround)
    {
        if (onGround && !_wasOnGround && _fallSpeed > LandingSpeed)
        {
            _sounds.Play(SoundId.Land);
        }
        else if (!onGround && _wasOnGround && own.Velocity.Y > 0f)
        {
            _sounds.Play(SoundId.Jump);
        }

        if (_ownBody.TookStep)
        {
            _sounds.Play(SoundId.Footstep, StepVolumeDb(own.Stance));
            _viewmodel.Step();
        }

        var sliding = own.Stance == Stance.Sliding;
        if (sliding && !_wasSliding)
        {
            _sounds.Play(SoundId.Slide);
        }

        _wasSliding = sliding;
        _fallSpeed = onGround ? 0f : Mathf.Max(_fallSpeed, -own.Velocity.Y);
        _wasOnGround = onGround;
    }

    /// <summary>Whole seconds left, counted against the server's clock; 0 while alive.</summary>
    private int RespawnSeconds(in PlayerState own)
    {
        if (own.IsAlive || own.RespawnTick == 0)
        {
            return 0;
        }

        var ticks = own.RespawnTick - _session.NewestServerTick;
        return (int)Math.Max(1, Math.Ceiling(ticks / (double)SimulationRate.TicksPerSecond));
    }

    private void LogStatsEverySecond(double delta)
    {
        _secondsSinceReport += delta;
        if (_secondsSinceReport < 1.0)
        {
            return;
        }

        _secondsSinceReport = 0;
        GD.Print(
            "client tick ", _session.CurrentTick, ", input slack ", _session.LastInputSlack,
            ", corrections ", _session.Corrections, ", position ", _session.PredictedState.Position,
            ", velocity ", _session.PredictedState.Velocity, ", ping ",
            _session.Stats.PingMilliseconds.ToString("F1", CultureInfo.InvariantCulture), " ms");
    }
}
