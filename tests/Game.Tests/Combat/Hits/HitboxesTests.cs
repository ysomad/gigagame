using Game.Combat;
using Game.Combat.Hits;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Combat.Hits;

public class HitboxesTests
{
    private static readonly Vector3 Bottom = new(0f, 1f, 0f);
    private static readonly Vector3 Top = new(0f, 2f, 0f);
    private const float Radius = 0.5f;

    [Test]
    public void ARayAcrossEntersTheRoundSide()
    {
        var hit = Hitboxes.TryEnterCapsule(
            Bottom, Top, Radius, new Vector3(-5f, 1.5f, 0f), new Vector3(10f, 0f, 0f), out var fraction);

        Assert.That(hit, Is.True);
        Assert.That(fraction, Is.EqualTo(0.45f).Within(1e-5f));
    }

    [Test]
    public void ARayAboveTheAxisEntersTheCap()
    {
        var hit = Hitboxes.TryEnterCapsule(
            Bottom, Top, Radius, new Vector3(-5f, 2.3f, 0f), new Vector3(10f, 0f, 0f), out var fraction);

        Assert.That(hit, Is.True);
        Assert.That(-5f + fraction * 10f, Is.EqualTo(-0.4f).Within(1e-4f), "sqrt(0.5² - 0.3²) before the axis");
    }

    [Test]
    public void ARayAlongTheAxisEntersTheEnd()
    {
        var hit = Hitboxes.TryEnterCapsule(
            Bottom, Top, Radius, new Vector3(0f, 10f, 0f), new Vector3(0f, -10f, 0f), out var fraction);

        Assert.That(hit, Is.True);
        Assert.That(10f - fraction * 10f, Is.EqualTo(2.5f).Within(1e-4f));
    }

    [Test]
    public void ARayPastTheCapsuleMisses()
    {
        var across = new Vector3(10f, 0f, 0f);

        Assert.That(
            Hitboxes.TryEnterCapsule(Bottom, Top, Radius, new Vector3(-5f, 2.6f, 0f), across, out _),
            Is.False,
            "above the cap");
        Assert.That(
            Hitboxes.TryEnterCapsule(Bottom, Top, Radius, new Vector3(-5f, 1.5f, 0.6f), across, out _),
            Is.False,
            "beside the side");
    }

    [Test]
    public void ARayThatStopsShortMisses()
    {
        var hit = Hitboxes.TryEnterCapsule(
            Bottom, Top, Radius, new Vector3(-5f, 1.5f, 0f), new Vector3(4f, 0f, 0f), out _);

        Assert.That(hit, Is.False);
    }

    [Test]
    public void ARayGoingAwayMisses()
    {
        var hit = Hitboxes.TryEnterCapsule(
            Bottom, Top, Radius, new Vector3(-5f, 1.5f, 0f), new Vector3(-10f, 0f, 0f), out _);

        Assert.That(hit, Is.False);
    }

    [Test]
    public void ARayStartingInsideEntersAtOnce()
    {
        var hit = Hitboxes.TryEnterCapsule(
            Bottom, Top, Radius, new Vector3(0.2f, 1.5f, 0f), new Vector3(10f, 0f, 0f), out var fraction);

        Assert.That(hit, Is.True);
        Assert.That(fraction, Is.Zero);
    }

    [Test]
    public void APointCapsuleIsASphere()
    {
        var hit = Hitboxes.TryEnterCapsule(
            Bottom, Bottom, Radius, new Vector3(-5f, 1f, 0f), new Vector3(10f, 0f, 0f), out var fraction);

        Assert.That(hit, Is.True);
        Assert.That(fraction, Is.EqualTo(0.45f).Within(1e-5f));
    }
}
