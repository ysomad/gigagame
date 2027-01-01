using Game.Characters;
using Game.Combat.Weapons;
using Game.Simulation;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Characters;

public class ViewmodelPoseTests
{
    private const float Tolerance = 1e-4f;
    private const float SightDistance = 0.22f;

    private static readonly WeaponStats Pistol = WeaponCatalog.Stats(WeaponId.Pistol1);
    private static readonly WeaponStats Shotgun = WeaponCatalog.Stats(WeaponId.Shotgun1);
    private static readonly Transform3D Hip = new(Basis.Identity, new Vector3(0.19f, -0.2f, -0.38f));
    private static readonly Vector3 RearSight = new(0f, 0.06f, 0.05f);
    private static readonly Vector3 FrontSight = new(0f, 0.065f, -0.4f);

    [Test]
    public void AStillMomentHoldsTheGunAtTheHip()
    {
        var still = new ViewmodelMoment();
        var scoped = ViewmodelPose.Scoped(RearSight, FrontSight, SightDistance, Transform3D.Identity);

        var rig = ViewmodelPose.Rig(ViewmodelMotion.Rifle, SightDistance, still);
        var held = ViewmodelPose.Held(ViewmodelMotion.Rifle, Hip, scoped, still);

        Assert.That(rig.IsEqualApprox(Transform3D.Identity), Is.True);
        Assert.That(held.IsEqualApprox(Hip), Is.True);
    }

    [Test]
    public void ScopedTheSightsLieOnTheViewAxisAhead()
    {
        var scoped = ViewmodelPose.Scoped(RearSight, FrontSight, SightDistance, Transform3D.Identity);

        var rear = scoped * RearSight;
        var front = scoped * FrontSight;

        Assert.That(rear.DistanceTo(new Vector3(0f, 0f, -SightDistance)), Is.LessThan(Tolerance));
        Assert.That(front.X, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(front.Y, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(front.Z, Is.LessThan(rear.Z));
    }

    [Test]
    public void AReloadLowersTheGunAndPutsItBack()
    {
        var scoped = ViewmodelPose.Scoped(RearSight, FrontSight, SightDistance, Transform3D.Identity);

        var middle = ViewmodelPose.Held(ViewmodelMotion.Rifle, Hip, scoped, new ViewmodelMoment { Reload = 0.4f });
        var end = ViewmodelPose.Held(ViewmodelMotion.Rifle, Hip, scoped, new ViewmodelMoment { Reload = 1f });

        Assert.That(middle.Origin.Y, Is.LessThan(Hip.Origin.Y - 0.05f));
        Assert.That(end.IsEqualApprox(Hip), Is.True);
    }

    [Test]
    public void AShotKicksAtOnceAndSettles()
    {
        var first = ViewmodelPose.Moment(ViewmodelAnimation.Fire, 0f, ViewmodelMotion.Pistol, Pistol);
        var last = ViewmodelPose.Moment(ViewmodelAnimation.Fire, 1f, ViewmodelMotion.Pistol, Pistol);

        Assert.That(first.Kick, Is.EqualTo(1f));
        Assert.That(last.Kick, Is.EqualTo(0f));
        Assert.That(ViewmodelPose.Rig(ViewmodelMotion.Pistol, SightDistance, first).Origin.Z, Is.GreaterThan(0f));
    }

    [Test]
    public void AShotgunIsPumpedWithinTheTimeBetweenShots()
    {
        var motion = ViewmodelMotion.Shotgun;
        var middle = (motion.CycleStart + motion.CycleEnd) / 2f;
        var seconds = ViewmodelPose.Seconds(ViewmodelAnimation.Fire, motion, Shotgun);
        var phase = middle * SimulationRate.ToSeconds(Shotgun.ShotTicks) / seconds;

        var moment = ViewmodelPose.Moment(ViewmodelAnimation.Fire, phase, motion, Shotgun);
        var hand = ViewmodelPose.LeftHand(motion, Vector3.Zero, moment);

        Assert.That(moment.Cycle, Is.EqualTo(middle).Within(Tolerance));
        Assert.That(hand.DistanceTo(motion.LeftHandCycle), Is.LessThan(Tolerance));
    }

    [Test]
    public void APistolIsNeverWorked()
    {
        var moment = ViewmodelPose.Moment(ViewmodelAnimation.Fire, 0.5f, ViewmodelMotion.Pistol, Pistol);

        Assert.That(moment.Cycle, Is.EqualTo(0f));
        Assert.That(ViewmodelPose.LeftHand(ViewmodelMotion.Pistol, Vector3.One, moment), Is.EqualTo(Vector3.One));
    }

    [Test]
    public void DrawingRaisesTheGunFromLow()
    {
        var start = ViewmodelPose.Moment(ViewmodelAnimation.Draw, 0f, ViewmodelMotion.Rifle, Pistol);
        var end = ViewmodelPose.Moment(ViewmodelAnimation.Draw, 1f, ViewmodelMotion.Rifle, Pistol);

        Assert.That(start.Draw, Is.EqualTo(1f));
        Assert.That(end.Draw, Is.EqualTo(0f));
    }

    [Test]
    public void AnAnimationTakesTheWeaponsOwnTime()
    {
        var reload = ViewmodelPose.Seconds(ViewmodelAnimation.Reload, ViewmodelMotion.Pistol, Pistol);
        var draw = ViewmodelPose.Seconds(ViewmodelAnimation.Draw, ViewmodelMotion.Pistol, Pistol);

        Assert.That(reload, Is.EqualTo(SimulationRate.ToSeconds(Pistol.ReloadTicks)));
        Assert.That(draw, Is.EqualTo(SimulationRate.ToSeconds(Pistol.DrawTicks)));
    }

    [Test]
    public void HoldIsStill()
    {
        var moment = ViewmodelPose.Moment(ViewmodelAnimation.Hold, 0.7f, ViewmodelMotion.Rifle, Pistol);

        Assert.That(moment, Is.EqualTo(new ViewmodelMoment()));
    }
}
