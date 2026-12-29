using Godot;

namespace Game.Maps;

/// <summary>
/// Holds the one loaded map, shared by the server and the client of a process. Physics queries see a map
/// only some physics frames after it enters the tree, so <see cref="IsReady"/> waits for them.
/// </summary>
public partial class MapHost : Node
{
    /// <summary>Bodies join the physics space on a physics frame; queries before that see an empty map.</summary>
    private const int PhysicsFramesBeforeReady = 2;

    private int _framesLeft;

    public string? CurrentName { get; private set; }

    public Node? Current { get; private set; }

    /// <summary>Loads <paramref name="name"/> unless it is already loaded, replacing any other map.</summary>
    public void Load(string name)
    {
        if (CurrentName == name)
        {
            return;
        }

        Current?.QueueFree();
        Current = MapList.Load(name);
        CurrentName = name;
        AddChild(Current);
        _framesLeft = PhysicsFramesBeforeReady;
    }

    /// <summary>The map is loaded and physics queries see it.</summary>
    public bool IsReady(string name) => CurrentName == name && _framesLeft == 0;

    public override void _PhysicsProcess(double delta)
    {
        if (_framesLeft > 0)
        {
            _framesLeft--;
        }
    }
}
