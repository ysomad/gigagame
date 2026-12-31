using NUnit.Framework;

namespace Game.Tests.Engine;

/// <summary>
/// Every map inside the real engine: spawns on solid ground with room to stand, pickups on the ground. Skip with
/// <c>--filter Category!=Engine</c> for a fast run.
/// </summary>
[Category("Engine")]
public class MapCheckTests
{
    [Test]
    public void EveryMapHasSpawnsAndPickupsOnTheGround()
    {
        var (exitCode, output) = GodotRunner.Run("--map-check");

        Assert.That(exitCode, Is.Zero, output);
        Assert.That(output, Does.Contain("map check passed"), output);
    }
}
