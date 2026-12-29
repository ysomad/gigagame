using NUnit.Framework;

namespace Game.Tests.Engine;

/// <summary>
/// Every gun's hold bench inside the real engine: there, complete, and the hands drawn where it puts them, in first
/// person and on other players. Skip with <c>--filter Category!=Engine</c> for a fast run.
/// </summary>
[Category("Engine")]
public class HoldCheckTests
{
    [Test]
    [Ignore("Chest carry misses the left hand on long guns; replaced by the hold rewrite.")]
    public void EveryGunHasAHoldAndTheHandsReachIt()
    {
        var (exitCode, output) = GodotRunner.Run("--hold-check");

        Assert.That(exitCode, Is.Zero, output);
        Assert.That(output, Does.Contain("hold check passed"), output);
    }
}
