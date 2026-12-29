using System;
using System.Collections.Generic;

using Godot;

namespace Game.Maps;

/// <summary>
/// Every map is a scene in <see cref="Folder"/>: add a scene there and it can be picked. Works in exports,
/// where scenes are remapped.
/// </summary>
public static class MapList
{
    public const string Folder = "res://Maps/";
    public const string Default = "DevArena";
    private const string SceneExtension = ".tscn";

    /// <summary>Map names in name order.</summary>
    public static string[] All()
    {
        var names = new List<string>();
        foreach (var file in ResourceLoader.ListDirectory(Folder))
        {
            if (file.EndsWith(SceneExtension, StringComparison.Ordinal))
            {
                var name = file[..^SceneExtension.Length];
                if (MapName.IsValid(name))
                {
                    names.Add(name);
                }
            }
        }

        names.Sort(StringComparer.Ordinal);
        return names.ToArray();
    }

    public static bool Exists(string name) => MapName.IsValid(name) && ResourceLoader.Exists(PathOf(name));

    private static string PathOf(string name) => Folder + name + SceneExtension;

    public static Node Load(string name)
    {
        if (!Exists(name))
        {
            throw new ArgumentException($"No map {name} in {Folder}.", nameof(name));
        }

        return GD.Load<PackedScene>(PathOf(name)).Instantiate();
    }
}
