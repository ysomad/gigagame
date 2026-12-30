using Game.Tests.Engine;

using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

using NUnit.Framework;

namespace Game.Tests;

/// <summary>
/// Game rules, entities, drawing and the wire never reach into a session: only <c>Client/</c> and <c>Server/</c>
/// (and the composition roots and debug views above them) know about <c>Game.Client</c> or <c>Game.Server</c>.
/// Reads the sources: a const read from a session class is inlined and invisible to reflection.
/// </summary>
public class LayeringTests
{
    private static readonly string[] SessionFree =
    {
        "Simulation", "Movement", "Combat", "Physics", "Maps", "Players", "Characters", "Effects", "Controls", "Net",
    };

    private static readonly Regex SessionReference = new(@"\bGame\.(Client|Server)\b");

    [Test]
    public void RulesEntitiesDrawingAndWireNeverReferenceASession()
    {
        var game = GodotRunner.FindGameDirectory();
        var offenders = new List<string>();
        foreach (var folder in SessionFree)
        {
            var files = Directory.EnumerateFiles(Path.Combine(game, folder), "*.cs", SearchOption.AllDirectories);
            foreach (var file in files)
            {
                if (SessionReference.IsMatch(File.ReadAllText(file)))
                {
                    offenders.Add(Path.GetRelativePath(game, file));
                }
            }
        }

        Assert.That(offenders, Is.Empty);
    }
}
