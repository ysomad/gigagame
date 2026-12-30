using NUnit.Framework;

namespace Game.Tests.Engine;

/// <summary>
/// Every gun's viewmodel and worldmodel inside the real engine: there, complete, and the hands drawn where they put
/// them, in first person and on other players. Skip with <c>--filter Category!=Engine</c> for a fast run.
/// </summary>
[Category("Engine")]
public class WeaponSetupCheckTests
{
    [Test]
    public void EveryGunHasItsSetupsAndTheHandsReachThem()
    {
        var (exitCode, output) = GodotRunner.Run("--weapon-setup-check");

        Assert.That(exitCode, Is.Zero, output);
        Assert.That(output, Does.Contain("weapon setup check passed"), output);
    }
}
