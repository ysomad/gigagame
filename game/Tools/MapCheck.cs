using Game.Maps;
using Game.Movement;

using System;
using System.Collections.Generic;

using Godot;

namespace Game.Tools;

/// <summary>
/// Checks every map in <see cref="MapList"/>: its spawns and pickups read, each spawn stands on solid ground with
/// room for a standing hull, and each pickup lies on the ground.
/// Run with <c>godot-mono --headless --path game -- --map-check</c>; exits 1 on failure.
/// </summary>
public partial class MapCheck : Node3D
{
    /// <summary>Ground farther than this below a spawn or pickup, in meters, fails.</summary>
    private const float GroundTolerance = 0.1f;

    /// <summary>The ray starts this far above the point, so ground right at it is found.</summary>
    private const float RayLift = 0.5f;

    /// <summary>Kept clear under the hull, so the ground it stands on is not counted as overlapping.</summary>
    private const float HullLift = 0.02f;

    private readonly List<string> _failures = new();

    public override async void _Ready()
    {
        foreach (var name in MapList.All())
        {
            var map = MapList.Load(name);
            AddChild(map);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            Check(name, map);
            RemoveChild(map);
            map.QueueFree();
        }

        foreach (var failure in _failures)
        {
            GD.PrintErr(failure);
        }

        GD.Print(_failures.Count == 0 ? "map check passed" : "map check FAILED: " + _failures.Count + " problems");
        GetTree().Quit(_failures.Count == 0 ? 0 : 1);
    }

    private void Check(string name, Node map)
    {
        var space = GetWorld3D().DirectSpaceState;
        try
        {
            foreach (var spawn in MapSpawns.Read(map))
            {
                ExpectGround(space, spawn.Feet, name + ": spawn at " + spawn.Feet);
                ExpectRoom(space, spawn.Feet, name + ": spawn at " + spawn.Feet);
            }

            foreach (var pickup in MapPickups.Read(map))
            {
                ExpectGround(space, pickup.Position, name + ": " + pickup.Weapon + " at " + pickup.Position);
            }
        }
        catch (Exception exception)
        {
            _failures.Add(name + ": " + exception.Message);
        }
    }

    private void ExpectGround(PhysicsDirectSpaceState3D space, Vector3 point, string what)
    {
        var from = point + Vector3.Up * RayLift;
        var query = PhysicsRayQueryParameters3D.Create(from, point + Vector3.Down * GroundTolerance);
        var hit = space.IntersectRay(query);
        if (hit.Count == 0)
        {
            _failures.Add(what + " has no ground within " + GroundTolerance + " m");
        }
        else if (hit["position"].AsVector3().Y > point.Y + GroundTolerance)
        {
            _failures.Add(what + " is under the ground");
        }
    }

    private void ExpectRoom(PhysicsDirectSpaceState3D space, Vector3 feet, string what)
    {
        var height = MovementSettings.HullHeight - HullLift;
        var shape = new BoxShape3D
        {
            Size = new Vector3(MovementSettings.HullHalfWidth * 2, height, MovementSettings.HullHalfWidth * 2),
        };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = shape,
            Transform = new Transform3D(Basis.Identity, feet + Vector3.Up * (HullLift + height / 2)),
        };
        if (space.IntersectShape(query, 1).Count > 0)
        {
            _failures.Add(what + " has no room for a standing player");
        }
    }
}
