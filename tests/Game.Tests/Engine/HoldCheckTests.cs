using NUnit.Framework;

namespace Game.Tests.Engine;

/// <summary>
/// Every gun's hold inside the real engine: there, complete, and the hands drawn where it puts them, in first
/// person and on other players. Skip with <c>--filter Category!=Engine</c> for a fast run.
/// </summary>
[Category("Engine")]
public class HoldCheckTests
{
    [Test]
    public void EveryGunHasAHoldAndTheHandsReachIt()
    {
        var (exitCode, output) = GodotRunner.Run("--hold-check");

        Assert.That(exitCode, Is.Zero, output);
        Assert.That(output, Does.Contain("hold check passed"), output);
    }
}
