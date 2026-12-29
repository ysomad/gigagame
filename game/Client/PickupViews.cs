using Game.Assets;
using Game.Combat.Pickups;

using System;

using Godot;

namespace Game.Client;

/// <summary>
/// The map's weapon pickups, drawn: each weapon floats and turns over its marker while it lies there, as the
/// newest snapshot says.
/// </summary>
public partial class PickupViews : Node3D
{
    private const float TurnPerSecond = 1.5f;
    private const float BobHeight = 0.08f;
    private const float BobPerSecond = 2f;

    private Node3D[] _views = Array.Empty<Node3D>();
    private WeaponPickup[] _pickups = Array.Empty<WeaponPickup>();
    private float _time;

    /// <summary>Draws <paramref name="pickups"/>, the loaded map's, in place of any drawn before.</summary>
    public void Build(WeaponPickup[] pickups)
    {
        foreach (var view in _views)
        {
            view.QueueFree();
        }

        _pickups = pickups;
        _views = new Node3D[pickups.Length];
        for (var i = 0; i < pickups.Length; i++)
        {
            var holder = new Node3D();
            var model = Weapon.Of(pickups[i].Weapon).CreateModel();

            // Turned about its middle, not its grip.
            model.Position = new Vector3(0f, 0f, Weapon.Of(pickups[i].Weapon).Length / 2f);
            holder.AddChild(model);
            AddChild(holder);
            _views[i] = holder;
        }
    }

    public WeaponPickup[] Pickups => _pickups;

    /// <summary>Where pickup <paramref name="index"/> lies.</summary>
    public Vector3 PositionOf(int index) => _pickups[index].Position + new Vector3(0f, PickupRules.FloatHeight, 0f);

    /// <summary>Bit i of <paramref name="onMap"/> set: pickup i lies there.</summary>
    public void Show(uint onMap, float delta)
    {
        _time += delta;
        var bob = Mathf.Sin(_time * BobPerSecond) * BobHeight;
        for (var i = 0; i < _views.Length; i++)
        {
            var view = _views[i];
            view.Visible = (onMap & (1u << i)) != 0;
            view.Position = _pickups[i].Position + new Vector3(0f, PickupRules.FloatHeight + bob, 0f);
            view.Rotation = new Vector3(0f, _time * TurnPerSecond, 0f);
        }
    }
}
