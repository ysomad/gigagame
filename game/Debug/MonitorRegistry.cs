using System;
using System.Collections.Generic;

using Godot;

namespace Game.Debug;

/// <summary>Adds custom monitors to Godot's <see cref="Performance"/> and removes them again.</summary>
public sealed class MonitorRegistry
{
    private readonly List<StringName> _ids = new();

    public void Add(string id, Func<double> read)
    {
        var name = new StringName(id);
        if (Performance.HasCustomMonitor(name))
        {
            return;
        }

        Performance.AddCustomMonitor(name, Callable.From(read));
        _ids.Add(name);
    }

    public void RemoveAll()
    {
        foreach (var id in _ids)
        {
            Performance.RemoveCustomMonitor(id);
        }

        _ids.Clear();
    }
}
