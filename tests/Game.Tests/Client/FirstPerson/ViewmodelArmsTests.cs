using Game.Client.FirstPerson;
using Game.Settings;

using NUnit.Framework;

using Godot;

namespace Game.Tests.Client.FirstPerson;

public class ViewmodelArmsTests
{
    private const float Reach = 0.62f;
    private const float Tolerance = 1e-4f;

    private static readonly float Slope = ViewmodelArms.ViewSlope(GraphicsSettings.MaxViewmodelFov);

    [Test]
    public void SlopeIsHalfTheVerticalFieldOfView()
    {
        Assert.That(ViewmodelArms.ViewSlope(90f), Is.EqualTo(1f).Within(Tolerance));
    }

    [Test]
    public void ShoulderBelowTheViewStaysWhereItIs()
    {
        var shoulder = new Vector3(-0.2f, -0.5f, 0.05f);

        var kept = ViewmodelArms.KeepCutOutOfView(shoulder, new Vector3(-0.1f, -0.2f, -0.4f), Reach, Slope);

        Assert.That(kept, Is.EqualTo(shoulder));
    }

    [Test]
    public void ShoulderSlidIntoViewGoesBelowItsEdgeAndStillReachesTheHand()
    {
        // A shotgun's support hand at the hip: sliding straight ahead put the shoulder half a meter ahead, at the edge.
        var hand = new Vector3(0.11f, -0.21f, -0.95f);
        var slid = new Vector3(-0.2f, -0.5f, -0.5f);

        var kept = ViewmodelArms.KeepCutOutOfView(slid, hand, Reach, Slope);

        Assert.That(kept.Y, Is.LessThanOrEqualTo(Slope * kept.Z - ViewmodelArms.CutMargin + Tolerance));
        Assert.That(kept.DistanceTo(hand), Is.LessThanOrEqualTo(Reach + Tolerance));
    }

    [Test]
    public void HandTooFarAboveTheEdgeIsStillReachedFromAsLowAsPossible()
    {
        // The sniper's support hand at the hip, too far up and ahead to reach from below the margin.
        var hand = new Vector3(0.09f, -0.29f, -1.1f);
        var slid = new Vector3(-0.2f, -0.5f, -0.59f);

        var kept = ViewmodelArms.KeepCutOutOfView(slid, hand, Reach, Slope);

        Assert.That(kept.DistanceTo(hand), Is.EqualTo(Reach).Within(Tolerance));
        Assert.That(kept.Y, Is.LessThan(Slope * kept.Z), "below the view's edge itself");
    }
}
