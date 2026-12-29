using NUnit.Framework;

namespace Game.Tests.Engine;

/// <summary>
/// The body players see against the hitbox the server hits, inside the real engine: every clip, phase and
/// blend. Skip with <c>--filter Category!=Engine</c> for a fast run.
/// </summary>
[Category("Engine")]
public class PoseCheckTests
{
    [Test]
    public void TheDrawnBodyIsTheHitbox()
    {
        var (exitCode, output) = GodotRunner.Run("--pose-check");

        Assert.That(exitCode, Is.Zero, output);
        Assert.That(output, Does.Contain("pose check passed"), output);
    }
}
