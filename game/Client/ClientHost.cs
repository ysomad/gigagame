using System;
using System.Globalization;

using Game.Audio;
using Game.Characters;
using Game.Combat;
using Game.Combat.Explosions;
using Game.Combat.Hits;
using Game.Combat.Pickups;
using Game.Combat.Projectiles;
using Game.Combat.Spawning;
using Game.Combat.Weapons;
using Game.Controls;
using Game.Effects;
using Game.Maps;
using Game.Movement;
using Game.Net.Messages;
using Game.Physics;
using Game.Settings;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.UI;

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

    /// <summary>A telescopic sight starts to darken the view this far up...</summary>
    private const float ScopeOverlayFadeFrom = 0.55f;

    /// <summary>...and fills it once this far up; the weapon then hides.</summary>
    private const float ScopeOverlayShown = 0.85f;

    /// <summary>
    /// Others' shots and blasts carry farther than their steps: as loud at twice the distance (6 dB).
    /// </summary>
    private const float GunfireCarryDb = 6f;

    /// <summary>A gun blowing up is the loudest thing in the game, near or far.</summary>
    private const float ExplosionVolumeDb = 12f;

    /// <summary>A projectile's fireball swells to this share of its splash radius.</summary>
    private const float BlastFireballShare = 0.4f;

    /// <summary>The eye drops fast, so a crouch answers at once, and rises a little slower.</summary>
    private const float EyeDropPerSecond = 20f;

    private const float EyeRisePerSecond = 12f;

    /// <summary>The camera leans this far left while sliding, in radians (about 3 degrees).</summary>
    private const float SlideRoll = 0.05f;

    /// <summary>
    /// Radians the view jerks up, and at most rolls as it shakes, when the own strike lands; and the share the field
    /// of view narrows, a lurch into the blow.
    /// </summary>
    private const float StrikePunchPitch = 0.08f;
    private const float StrikePunchRoll = 0.045f;
    private const float StrikePunchHertz = 30f;
    private const float StrikePunchZoom = 0.08f;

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
    private readonly Character[] _characters = new Character[MatchLimits.MaxPlayers - 1];
    private readonly PlayerState[] _others = new PlayerState[MatchLimits.MaxPlayers];

    /// <summary>Per shown other: whose state the slot held last frame and whether they slid then.</summary>
    private readonly int[] _otherSlotEntity = new int[MatchLimits.MaxPlayers];
    private readonly bool[] _otherWasSliding = new bool[MatchLimits.MaxPlayers];
    private int _othersShown;
    private readonly Camera3D _camera = new();
    private readonly Viewmodel _viewmodel = new();
    private readonly Character _ownBody = new(CharacterView.OwnBody);
    private readonly Character _ownShadow = new(CharacterView.OwnShadow);
    private readonly ShotEffects _effects = new();
    private readonly PickupViews _pickupViews = new();
    private readonly GunBlast _gunBlast = new();
    private readonly ProjectileTracks _projectiles = new();
    private readonly ProjectileViews _projectileViews = new();
    private readonly ProjectileBlast[] _blasts = new ProjectileBlast[ProjectileTracks.Capacity];
    private readonly SoundPlayer _sounds = new();
    private readonly Crosshair _crosshair = Crosshair.Create();
    private readonly ScopeOverlay _scopeOverlay = ScopeOverlay.Create();
    private readonly Hud _hud = Hud.Create();
    private readonly SettingsMenu _menu;
    private readonly Scoreboard _scoreboard;
    private readonly ColorRect _cover = new() { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
    private ClientState _lastState;
    private bool _wasPlaying;
    private double _secondsSinceReport;
    private float _eyeHeight = MovementSettings.EyeHeight;

    /// <summary>0 at the hip, 1 with the sights up; follows the own Scoped state smoothly.</summary>
    private float _scope;

    /// <summary>Looking through a telescopic sight: the lens fills the view, the weapon is hidden.</summary>
    private bool _throughScope;
    private float _slideRoll;

    /// <summary>
    /// The own last strike looked to land: its hit is heard and felt at once, not when the server answers.
    /// </summary>
    private bool _ownStrikeLands;
    private byte _faceSpawnSerial;

    /// <summary>An error ended the connection: nothing more runs until the host is freed.</summary>
    private bool _failed;

    /// <summary>The loaded map's spawns, to face a new life the way its spawn does.</summary>
    private SpawnPoint[] _spawns = [];
    private bool _wasOnGround = true;
    private bool _wasSliding;
    private float _fallSpeed;
    private bool _wasReloading;
    private WeaponId _lastWeapon;
    private WeaponId _lastHolstered;
    private uint _lastPickupsOnMap;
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
        _menu = SettingsMenu.Create(settings, () => _ended(string.Empty));
        _scoreboard = Scoreboard.Create(NameOf, _session.ColorOf);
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
        AddChild(_pickupViews);
        AddChild(_gunBlast);
        AddChild(_projectileViews);
        AddChild(_sounds);
        AddChild(_ownBody);
        AddChild(_ownShadow);
        for (var i = 0; i < _characters.Length; i++)
        {
            _characters[i] = new Character();
            AddChild(_characters[i]);
        }

        var ui = new CanvasLayer();
        AddChild(ui);
        ui.AddChild(_scopeOverlay);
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

    public ClientState State => _session.State;

    /// <inheritdoc cref="ClientSession.ConnectSecondsLeft"/>
    public double ConnectSecondsLeft => _session.ConnectSecondsLeft;

    /// <summary>
    /// A frame of the match. An error ends the connection with its message on the connect screen, not a frozen or
    /// black view.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_failed)
        {
            return;
        }

        try
        {
            Frame(delta);
        }
        catch (Exception exception)
        {
            _failed = true;
            GD.PrintErr("client error: ", exception);
            _ended(Texts.Error(exception.Message));
        }
    }

    private void Frame(double delta)
    {
        var predicted = _session.PredictedState;
        _input.LimitYaw(PlayerMovement.LimitYaw(predicted, YawAngle.FromRadians(_input.YawRadians)));
        _input.HeldSlot = WeaponCatalog.SlotOf(predicted.Weapon);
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
        _viewmodel.Visible = own.IsAlive && !_throughScope;
        if (!WarmUp((float)delta))
        {
            DrawOthers();
        }

        _pickupViews.Show(_session.PickupsOnMap, (float)delta);
        PlayPickupsTaken(_session.PickupsOnMap);
        _hud.ShowPickUp(PickupInReach(_session.PredictedState, _session.PickupsOnMap));
        PlayOwnAttacks();
        PlayWeaponSounds(own);
        HandleEvents();
        ShowProjectiles((float)delta);
        PlayMovementSounds(_session.PredictedState, onGround);
        var tick = _session.CurrentTick;
        _hud.Show(own, tick, RespawnSeconds(own), PlayerMovement.SlideCooldownLeft(own, tick));
        _hud.ShowStats(
            _settings.ShowFps, _settings.ShowPing, _session.Stats.PingMilliseconds,
            _session.Stats.SnapshotLossPercent, delta);
        _scoreboard.Refresh(
            Input.IsActionPressed(InputActions.Scoreboard) && !_menu.Visible,
            _session.Scores,
            _session.ScoreboardVersion,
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
        var weapon = WeaponCatalog.Of(own.Weapon);
        var stats = weapon.Stats;
        var halfWidth = Mathf.Tan(Mathf.DegToRad(_settings.Fov) / 2f);
        var zoom = Mathf.Lerp(1f, stats.ScopeZoom, _scope);
        var punch = 1f + StrikePunchZoom * _viewmodel.StrikeImpact;
        _camera.Fov = Mathf.RadToDeg(2f * Mathf.Atan(halfWidth / (zoom * punch)));
        _input.LookScale = 1f / zoom;
        var lens = own.IsAlive && weapon.Optic == WeaponOptic.Scope
            ? Mathf.InverseLerp(ScopeOverlayFadeFrom, ScopeOverlayShown, _scope)
            : 0f;
        _throughScope = lens >= 1f;
        var steady = stats.ScopeInTicks > 0 ? own.ScopeTicks / (float)stats.ScopeInTicks : 1f;
        _scopeOverlay.Show(Mathf.Clamp(lens, 0f, 1f), steady, delta);
        _crosshair.ShowDot(_scope < ScopeDotHidden && !_throughScope);
    }

    private void ApplySettings()
    {
        _camera.Fov = _settings.Fov;
        ViewmodelMaterial.SetFov(_settings.Graphics.ViewmodelFov);
        _viewmodel.ShowArms = _settings.ShowHands;
    }

    /// <summary>
    /// The own body (torso and legs) plays the clips others see, set further back while low, and is drawn unless
    /// the settings hide the legs (its steps are still heard); the shadow is the whole body, where the player is.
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
        _ownBody.Visible = _ownBody.Visible && _settings.ShowLegs;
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
            _pickupViews.Build(MapPickups.Read(_maps.Current!));
            _spawns = MapSpawns.Read(_maps.Current!);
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
            _ended(_wasPlaying ? Texts.ConnectionLost
                : _session.TimedOut ? Texts.ServerDidNotAnswer : Texts.CouldNotConnect);
            return true;
        }

        return false;
    }

    /// <summary>A new life starts looking where its spawn faces, toward the map's center.</summary>
    private void FaceNewSpawn(in PlayerState own)
    {
        if (own.SpawnSerial == _faceSpawnSerial || !own.IsAlive)
        {
            return;
        }

        _faceSpawnSerial = own.SpawnSerial;
        _input.FaceYaw(YawAngle.ToRadians(SpawnPoint.YawNearest(_spawns, own.Position, own.Yaw)));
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
        var punch = Mathf.Ease(_viewmodel.StrikeImpact, 2f);
        var shake = Mathf.Sin(punch * StrikePunchHertz) * StrikePunchRoll * punch;
        _camera.Rotation = new Vector3(_input.PitchRadians + StrikePunchPitch * punch, _input.YawRadians, roll + shake);
    }

    /// <summary>
    /// The first frames after joining draw, under a black cover, what only a fight shows: both bodies, every
    /// gun's viewmodel, and the own shot's flash and tracer. The GPU builds their pipelines now; built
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
            _viewmodel.EndWarmUp();
            return false;
        }

        _viewmodel.WarmUp();

        var eye = _camera.GlobalPosition;
        var forward = -_camera.GlobalBasis.Z;
        var ahead = eye + forward * WarmUpDistance;
        // One of each body, side by side.
        var feet = ahead - new Vector3(0f, MovementSettings.EyeHeight, 0f);
        var side = _camera.GlobalBasis.X * WarmUpSpacing;
        foreach (var body in Enum.GetValues<BodyId>())
        {
            _characters[(int)body].WarmUp(feet + side * (int)body, _input.YawRadians, body);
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
        for (var i = 0; i < _characters.Length; i++)
        {
            if (i < count)
            {
                ShowOther(i);
            }
            else
            {
                _characters[i].Visible = false;
            }
        }
    }

    private void ShowOther(int index)
    {
        var character = _characters[index];
        ref readonly var other = ref _others[index];
        character.Show(other, _session.ColorOf(other.EntityId));
        if (character.TookStep)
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

    /// <summary>
    /// Predicted shots show at once: kick, flash, a tracer per pellet and sound; a strike is a kick (the own body
    /// plays it) with a whoosh, and one that looks to land on someone drawn jolts the camera with a thud. Damage
    /// waits for the server.
    /// </summary>
    private void PlayOwnAttacks()
    {
        while (_session.OwnAttacks.TryDequeue(out var attack))
        {
            if (attack.Kind == AttackKind.Strike)
            {
                _ownStrikeLands = StrikeLands();
                _viewmodel.Strike(_ownStrikeLands);
                _sounds.Play(SoundId.StrikeSwing);
                if (_ownStrikeLands)
                {
                    _sounds.PlayLater(SoundId.StrikeHit, Viewmodel.StrikeImpactSeconds, flat: true);
                }
            }
            else if (attack.Kind == AttackKind.Shot && attack.HasProjectile)
            {
                LaunchOwn(attack.Projectile);
            }
            else if (attack.Kind == AttackKind.Shot)
            {
                var weapon = WeaponCatalog.Of(_session.PredictedState.Weapon);
                var stats = weapon.Stats;
                _viewmodel.Kick();
                var muzzle = ViewmodelMaterial.SeenByMain(_camera, _viewmodel.Muzzle);
                var aim = ShotSpread.Direction(
                    -_camera.GlobalBasis.Z, attack.Spread, _session.MatchSeed, _session.OwnEntityId, attack.Tick);
                var spread = stats.PelletSpreadFor(attack.Scoped);
                var range = stats.RangeFor(attack.Scoped);
                for (var pellet = 0; pellet < stats.Pellets; pellet++)
                {
                    var direction = PelletPattern.Direction(aim, pellet, stats.Pellets, spread);
                    _effects.Fire(muzzle, ShotEnd(direction, range), range);
                }

                _sounds.Play(weapon.ShotSound, weapon.ShotVolumeDb);
                PlayCycle(weapon, flat: true, muzzle);
            }
        }
    }

    /// <summary>
    /// The own projectile shows at once: kick, flash and sound, and the projectile leaving the drawn muzzle on the line
    /// the server will fly it on.
    /// </summary>
    private void LaunchOwn(in Projectile projectile)
    {
        var weapon = WeaponCatalog.Of(projectile.Weapon);
        _viewmodel.Kick();
        var muzzle = ViewmodelMaterial.SeenByMain(_camera, _viewmodel.Muzzle);
        _effects.Fire(muzzle, muzzle, 0f);
        var index = _projectiles.AddOwn(projectile, _world);
        if (index >= 0)
        {
            _projectileViews.StartAtMuzzle(index, muzzle - projectile.Origin);
        }

        _sounds.Play(weapon.ShotSound, weapon.ShotVolumeDb);
    }

    /// <summary>
    /// What the server said about projectiles, then each where it is at the time others are drawn at; one that got to
    /// where it exploded bursts there, as loud as a gun going off.
    /// </summary>
    private void ShowProjectiles(float delta)
    {
        var ownId = _session.OwnEntityId;
        while (_session.ProjectileEvents.TryDequeue(out var projectileEvent))
        {
            var projectile = projectileEvent.Projectile;
            if (projectileEvent.Kind == ProjectileEventKind.Launched && projectile.OwnerEntityId != ownId)
            {
                var weapon = WeaponCatalog.Of(projectile.Weapon);
                _sounds.PlayAt(weapon.ShotSound, projectile.Origin, GunfireCarryDb + weapon.ShotVolumeDb);
            }

            _projectiles.Apply(projectileEvent, ownId, _world);
        }

        var time = _session.OthersDrawTime;
        var count = _projectiles.Advance(time, _blasts);
        for (var i = 0; i < count; i++)
        {
            var blast = _blasts[i];
            _gunBlast.Flash(blast.Position, WeaponCatalog.Stats(blast.Weapon).SplashRadius * BlastFireballShare);
            _sounds.PlayAt(SoundId.GunExplosion, blast.Position, ExplosionVolumeDb);
        }

        _projectileViews.Show(_projectiles, time, delta);
    }

    /// <summary>A pump or bolt worked after a shot, heard as the viewmodel works it.</summary>
    private void PlayCycle(WeaponDefinition weapon, bool flat, Vector3 at)
    {
        if (weapon.CycleSound is not { } cycle)
        {
            return;
        }

        var shotSeconds = SimulationRate.ToSeconds(weapon.Stats.ShotTicks);
        _sounds.PlayLater(cycle, ViewmodelMotion.Of(weapon.Family).CycleStart * shotSeconds, flat, at);
    }

    /// <summary>
    /// A weapon lying in the own player's reach that the use key would take, to offer it; null when none. One whose
    /// slot is free is taken on touch, so never offered.
    /// </summary>
    private WeaponId? PickupInReach(in PlayerState own, uint onMap)
    {
        if (!own.IsAlive)
        {
            return null;
        }

        var pickups = _pickupViews.Pickups;
        for (var i = 0; i < pickups.Length; i++)
        {
            if ((onMap & (1u << i)) != 0 && PickupRules.IsInReach(own, pickups[i])
                && !PickupRules.IsSlotFree(own, pickups[i].Weapon))
            {
                return pickups[i].Weapon;
            }
        }

        return null;
    }

    /// <summary>A weapon taken from the map, heard where it lay.</summary>
    private void PlayPickupsTaken(uint onMap)
    {
        var taken = _lastPickupsOnMap & ~onMap;
        _lastPickupsOnMap = onMap;
        for (var i = 0; taken != 0 && i < _pickupViews.Pickups.Length; i++)
        {
            if ((taken & (1u << i)) != 0)
            {
                _sounds.PlayAt(SoundId.WeaponPickup, _pickupViews.PositionOf(i));
            }
        }
    }

    /// <summary>A sound as a reload starts, and as another weapon is drawn.</summary>
    private void PlayWeaponSounds(in PlayerState own)
    {
        if (own.IsAlive && own.Weapon != _lastWeapon && own.Weapon == _lastHolstered)
        {
            _sounds.Play(SoundId.WeaponDraw);
        }

        _lastWeapon = own.Weapon;
        _lastHolstered = own.HasHolstered ? own.HolsteredWeapon : own.Weapon;

        if (own.IsReloading && !_wasReloading)
        {
            _sounds.Play(WeaponCatalog.Of(own.Weapon).ReloadSound);
        }

        _wasReloading = own.IsReloading;
    }

    /// <summary>Where the own shot meets the map, for the tracer; players are judged on the server.</summary>
    private Vector3 ShotEnd(Vector3 direction, float range)
    {
        var eye = _camera.GlobalPosition;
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
                if (combatEvent.AttackerId == combatEvent.VictimId && IsGunBlast(combatEvent))
                {
                    BlowUpGun(combatEvent, ownId);
                }
            }
            else if (combatEvent.Kind == CombatEventKind.Attacked)
            {
                OnOtherAttack(combatEvent);
            }
        }
    }

    /// <summary>A self kill by a gun blowing up: a shot of one that can.</summary>
    private static bool IsGunBlast(in CombatEvent killed) =>
        killed.Attack == AttackKind.Shot && GunExplosion.CanExplode(killed.Weapon);

    /// <summary>
    /// Another player's shot: flash, tracer and sound from their drawn pistol to where the server says it
    /// stopped. Their strike is heard where it reached; its clip is in their pose.
    /// </summary>
    private void OnOtherAttack(in CombatEvent attack)
    {
        if (attack.Attack == AttackKind.Strike)
        {
            _sounds.PlayAt(SoundId.StrikeSwing, attack.Position);
            return;
        }

        if (attack.Attack != AttackKind.Shot)
        {
            return;
        }

        for (var i = 0; i < _othersShown && i < _characters.Length; i++)
        {
            if (_others[i].EntityId == attack.AttackerId && _characters[i].Visible)
            {
                var weapon = WeaponCatalog.Of(attack.Weapon);
                var stats = weapon.Stats;
                var muzzle = _characters[i].Muzzle;
                var toEnd = attack.Position - muzzle;
                var distance = toEnd.Length();
                var aim = distance > 1e-4f ? toEnd / distance : -_characters[i].GlobalBasis.Z;
                var spread = stats.PelletSpreadFor(_others[i].Scoped);
                var range = stats.RangeFor(_others[i].Scoped);
                for (var pellet = 0; pellet < stats.Pellets; pellet++)
                {
                    var direction = PelletPattern.Direction(aim, pellet, stats.Pellets, spread);
                    _effects.Fire(muzzle, muzzle + direction * distance, range);
                }

                _sounds.PlayAt(weapon.ShotSound, muzzle, GunfireCarryDb + weapon.ShotVolumeDb);
                PlayCycle(weapon, flat: false, muzzle);
                return;
            }
        }
    }

    /// <summary>
    /// A gun blew up in its holder's hands (a self kill by a shot of a gun that can; a fall has no attack): its
    /// pieces fly from where it is drawn, the own one from where the viewmodel shows it, and the holder is drawn
    /// without it.
    /// </summary>
    private void BlowUpGun(in CombatEvent killed, int ownId)
    {
        var at = killed.Position;
        if (killed.VictimId == ownId)
        {
            var own = _session.PredictedState;
            var gun = _viewmodel.WeaponModel.GlobalTransform;
            gun.Origin = ViewmodelMaterial.SeenByMain(_camera, gun.Origin);
            _gunBlast.Burst(killed.Weapon, gun, _session.MatchSeed, ownId, own.SpawnSerial);
            _ownShadow.BlowUpWeapon();
            _sounds.Play(SoundId.GunExplosion, ExplosionVolumeDb);
            return;
        }

        for (var i = 0; i < _othersShown && i < _characters.Length; i++)
        {
            if (_others[i].EntityId != killed.VictimId)
            {
                continue;
            }

            var character = _characters[i];
            if (!character.TryGetHeldWeapon(out var gun))
            {
                var eye = Aim.Eye(_others[i]);
                gun = new Transform3D(character.GlobalBasis, GunExplosion.Origin(eye, -character.GlobalBasis.Z));
            }

            _gunBlast.Burst(killed.Weapon, gun, _session.MatchSeed, killed.VictimId, _others[i].SpawnSerial);
            character.BlowUpWeapon();
            at = gun.Origin;
            break;
        }

        _sounds.PlayAt(SoundId.GunExplosion, at, ExplosionVolumeDb);
    }

    private void OnHit(in CombatEvent hit, int ownId)
    {
        if (hit.Attack == AttackKind.Strike && hit.AttackerId == ownId && !_ownStrikeLands)
        {
            _viewmodel.StrikeLanded();
            _sounds.Play(SoundId.StrikeHit);
        }
        else if (hit.Attack == AttackKind.Strike && hit.AttackerId != ownId)
        {
            _sounds.Play(SoundId.StrikeHit);
        }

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

    /// <summary>
    /// The own strike reaches someone as drawn now, the way the server judges it against what the striker saw
    /// (<see cref="StrikeRules.FindTarget"/>).
    /// </summary>
    private bool StrikeLands()
    {
        var own = _session.PredictedState;
        var others = _others.AsSpan(0, _othersShown);
        return StrikeRules.FindTarget(Aim.Eye(own), -_camera.GlobalBasis.Z, _world, others, out _) >= 0;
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

    /// <summary>Debug builds only: debug text never ships in release.</summary>
    private void LogStatsEverySecond(double delta)
    {
        if (!OS.IsDebugBuild())
        {
            return;
        }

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
