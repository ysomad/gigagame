using Game.Combat.Hits;
using Game.Effects;
using Game.Movement;
using Game.Players;
using Game.Simulation;
using Game.Simulation.Packing;
using Game.Simulation.Poses;

using Godot;

namespace Game.Characters;

/// <summary>
/// Draws a player: another one from interpolated state, or the own body under the first-person camera
/// (<see cref="CharacterView"/>). Their character (the mannequin in <see cref="PlayerColors"/>)
/// holding their weapon if imported, else a glowing box with a nose. Its body takes the pose of the state,
/// the one the hitboxes (<see cref="Game.Combat.Hitboxes"/>) have, and reports each foot of a walking clip
/// that touches down (<see cref="TookStep"/>).
/// </summary>
public partial class Character : Node3D
{
    /// <summary>No player has it, so the first real one dresses the slot anew.</summary>
    private const int WarmUpEntityId = int.MinValue;

    private static readonly Color BodyColor = new(1f, 0.15f, 0.7f);
    private static readonly Color NoseColor = new(0.1f, 1f, 0.9f);
    private static readonly Vector3 NoseSize = new(0.2f, 0.12f, 0.3f);

    private readonly CharacterView _view;
    private CharacterModel? _character;
    private Node3D? _box;
    private int _entityId = -1;
    private Color _color;
    private BodyId _body;

    /// <summary>The life whose gun blew up, drawn without it until the next; -1 for none.</summary>
    private int _blownSpawnSerial = -1;
    private byte _spawnSerial;

    /// <summary>Where this player's shots leave the barrel as drawn, in world space; the eye without a model.</summary>
    public Vector3 Muzzle => _character is { IsLoaded: true } character
        ? character.Muzzle
        : GlobalPosition + new Vector3(0f, MovementSettings.EyeHeight, 0f);

    /// <summary>Where the drawn hips are, from the player's feet along the ground; zero without a model.</summary>
    public Vector3 HipsOffset => _character is { IsLoaded: true } character ? character.HipsOffset : Vector3.Zero;

    /// <summary>The held weapon as drawn, in world space; false without a model holding one.</summary>
    public bool TryGetHeldWeapon(out Transform3D weapon)
    {
        var held = _character is { IsLoaded: true } character ? character.HeldWeapon : null;
        weapon = held?.GlobalTransform ?? Transform3D.Identity;
        return held != null && held.Visible;
    }

    /// <summary>The gun blew up: drawn without it for the rest of this life.</summary>
    public void BlowUpWeapon()
    {
        _blownSpawnSerial = _spawnSerial;
    }

    /// <summary>A drawn foot touched down this frame.</summary>
    public bool TookStep { get; private set; }

    public Character(CharacterView view = CharacterView.Other)
    {
        _view = view;
    }

    public override void _Ready()
    {
        Visible = false;
    }

    /// <summary>
    /// Stands a character of <paramref name="body"/> holding the pistol at <paramref name="position"/>, facing
    /// <paramref name="yaw"/> (radians), so the GPU builds what drawing a player needs before one comes into sight.
    /// Built then, it froze the game for a tenth of a second as the first player showed up.
    /// </summary>
    public void WarmUp(Vector3 position, float yaw, BodyId body)
    {
        Visible = true;
        Dress(WarmUpEntityId, body, PlayerColors.At(0));
        Position = position;
        Rotation = new Vector3(0f, yaw, 0f);
    }

    /// <param name="color">The player's <see cref="PlayerColors"/> color, from the session.</param>
    public void Show(in PlayerState state, Color color)
    {
        TookStep = false;

        // A dead body stays where it fell, playing its death, until the respawn.
        Visible = state.IsAlive || state.Pose.Clip == PoseClip.Death;
        if (!Visible)
        {
            return;
        }

        Dress(state.EntityId, state.Body, color);
        Position = state.Position;
        Rotation = new Vector3(0f, YawAngle.ToRadians(state.Yaw), 0f);
        if (_box != null)
        {
            _box.Scale = new Vector3(1f, MovementSettings.HullHeightOf(state.Stance) / MovementSettings.HullHeight, 1f);
            return;
        }

        var character = _character!;
        _spawnSerial = state.SpawnSerial;
        character.ShowWeapon(state.Weapon, state.SpawnSerial != _blownSpawnSerial);
        character.ShowPose(state.Pose);
        TookStep = character.TookStep(state.Pose);
    }

    /// <summary>
    /// Dresses the slot for <paramref name="entityId"/> when it starts drawing another player: the character it has
    /// when the body is the same, repainted, or a new one; a box stands in when the model is not imported.
    /// </summary>
    private void Dress(int entityId, BodyId body, Color color)
    {
        if (entityId == _entityId && body == _body && color == _color)
        {
            return;
        }

        _entityId = entityId;
        _blownSpawnSerial = -1;
        if (body == _body && (_character != null || _box != null))
        {
            _character?.Reuse(color);
            _color = color;
            return;
        }

        _body = body;
        _color = color;
        _character?.QueueFree();
        _box?.QueueFree();
        _box = null;
        _character = new CharacterModel(color, body, _view);
        AddChild(_character);

        // The own body has no stand-in: a box around the eye would hide the view.
        if (!_character.IsLoaded && _view == CharacterView.Other)
        {
            _box = CreateBox();
            AddChild(_box);
        }
    }

    /// <summary>Feet at the origin, so scaling the height keeps it on the ground.</summary>
    private static Node3D CreateBox()
    {
        var root = new Node3D();
        var size = new Vector3(
            MovementSettings.HullHalfWidth * 2f, MovementSettings.HullHeight, MovementSettings.HullHalfWidth * 2f);
        var box = Neon.Box(size, BodyColor);
        box.Position = new Vector3(0f, size.Y / 2f, 0f);
        root.AddChild(box);
        var nose = Neon.Box(NoseSize, NoseColor);

        // Forward is -Z, as in the simulation's yaw.
        var noseZ = -(MovementSettings.HullHalfWidth + NoseSize.Z / 2f);
        nose.Position = new Vector3(0f, MovementSettings.EyeHeight, noseZ);
        root.AddChild(nose);
        return root;
    }
}
