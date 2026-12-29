using NUnit.Framework;

namespace Game.Tests.Engine;

/// <summary>
/// The Jolt adapter against the exact test world on the same shapes, inside the real engine. Skip with
/// <c>--filter Category!=Engine</c> for a fast run.
/// </summary>
[Category("Engine")]
public class PhysicsCheckTests
{
    [Test]
    public void JoltMatchesTheAnalyticWorld()
    {
        var (exitCode, output) = GodotRunner.Run("--physics-check");

        Assert.That(exitCode, Is.Zero, output);
        Assert.That(output, Does.Contain("physics check passed"), output);
    }
}
