using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

using Game.Tests.Engine;

using NUnit.Framework;

namespace Game.Tests;

/// <summary>
/// Game rules, entities, drawing and the wire never reach into a session: only <c>Client/</c> and <c>Server/</c>
/// (and the composition roots and debug views above them) know about <c>Game.Client</c> or <c>Game.Server</c>.
/// Reads the sources: a const read from a session class is inlined and invisible to reflection.
/// </summary>
public partial class LayeringTests
{
    private static readonly string[] SessionFree =
    [
        "Simulation", "Movement", "Combat", "Physics", "Maps", "Players", "Characters", "Effects", "Controls", "Net",
    ];

    [GeneratedRegex(@"\bGame\.(Client|Server)\b")]
    private static partial Regex SessionReference();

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
                if (SessionReference().IsMatch(File.ReadAllText(file)))
                {
                    offenders.Add(Path.GetRelativePath(game, file));
                }
            }
        }

        Assert.That(offenders, Is.Empty);
    }
}
