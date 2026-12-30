using Game.Settings;
using Game.Tests.Engine;

using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;

using NUnit.Framework;

namespace Game.Tests.Settings;

public class InputActionsTests
{
    /// <summary>
    /// An action missing from project.godot is never pressed, without a word. Reads the field names, not their
    /// values: a <see cref="Godot.StringName"/> needs the engine.
    /// </summary>
    [Test]
    public void EveryActionIsBoundInTheProject()
    {
        var project = File.ReadAllText(Path.Combine(GodotRunner.FindGameDirectory(), "project.godot"));
        var fields = typeof(InputActions).GetFields(BindingFlags.Public | BindingFlags.Static);
        Assert.That(fields, Is.Not.Empty);
        foreach (var field in fields)
        {
            var action = Regex.Replace(field.Name, "(?<=[a-z0-9])([A-Z])", "_$1").ToLowerInvariant();
            Assert.That(project, Does.Contain($"\n{action}={{"), field.Name);
        }
    }
}
