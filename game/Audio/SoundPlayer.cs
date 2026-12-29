using System;

using Godot;

namespace Game.Audio;

/// <summary>
/// Plays game sounds from small pools of players made once: flat for the own player and the UI,
/// positioned for the world. Streams load once at start; missing ones stay silent.
/// </summary>
public partial class SoundPlayer : Node3D
{
    private const int FlatVoices = 8;
    private const int WorldVoices = 16;

    private readonly AudioStream?[] _streams = new AudioStream?[Enum.GetValues<SoundId>().Length];
    private readonly AudioStreamPlayer[] _flat = new AudioStreamPlayer[FlatVoices];
    private readonly AudioStreamPlayer3D[] _world = new AudioStreamPlayer3D[WorldVoices];
    private int _nextFlat;
    private int _nextWorld;

    public override void _Ready()
    {
        foreach (var id in Enum.GetValues<SoundId>())
        {
            var path = SoundPaths.Of(id);
            _streams[(int)id] = ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
        }

        for (var i = 0; i < _flat.Length; i++)
        {
            _flat[i] = new AudioStreamPlayer();
            AddChild(_flat[i]);
        }

        for (var i = 0; i < _world.Length; i++)
        {
            _world[i] = new AudioStreamPlayer3D { TopLevel = true, Bus = SoundPaths.SfxBus };
            AddChild(_world[i]);
        }
    }

    /// <summary>
    /// Heard as if at the listener: the own player's sounds and the UI; <paramref name="volumeDb"/> on top
    /// of the sound's own.
    /// </summary>
    public void Play(SoundId id, float volumeDb = 0f)
    {
        var stream = _streams[(int)id];
        if (stream == null)
        {
            return;
        }

        var voice = _flat[_nextFlat];
        _nextFlat = (_nextFlat + 1) % _flat.Length;
        voice.Bus = SoundPaths.BusOf(id);
        voice.VolumeDb = volumeDb;
        voice.Stream = stream;
        voice.Play();
    }

    public void PlayAt(SoundId id, Vector3 position, float volumeDb = 0f)
    {
        var stream = _streams[(int)id];
        if (stream == null)
        {
            return;
        }

        var voice = _world[_nextWorld];
        _nextWorld = (_nextWorld + 1) % _world.Length;
        voice.GlobalPosition = position;
        voice.VolumeDb = volumeDb;
        voice.Stream = stream;
        voice.Play();
    }
}
