using System;
using System.IO;

using Game.Audio;
using Game.Tests.Engine;

using NUnit.Framework;

namespace Game.Tests.Audio;

public class SoundPathsTests
{
    /// <summary>A missing file plays nothing without a word, so the whole game went silent unnoticed.</summary>
    [Test]
    public void EverySoundHasAFile()
    {
        var game = GodotRunner.FindGameDirectory();
        foreach (var id in Enum.GetValues<SoundId>())
        {
            var path = SoundPaths.Of(id);
            Assert.That(File.Exists(Path.Combine(game, path["res://".Length..])), Is.True, $"{id}: {path}");
        }
    }
}
