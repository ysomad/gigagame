using Game.Settings;

using System.Collections.Generic;

using Godot;
using NUnit.Framework;

namespace Game.Tests.Settings;

public class ResolutionsTests
{
    private readonly List<Vector2I> _choices = new();

    [Test]
    public void WindowedOffersWhatFitsTheUsableScreen()
    {
        Resolutions.Choices(DisplayMode.Windowed, new Vector2I(1920, 1080), new Vector2I(1920, 1040), _choices);

        Assert.That(_choices, Does.Contain(new Vector2I(1600, 900)));
        Assert.That(_choices, Does.Not.Contain(new Vector2I(1920, 1080)));
        for (var i = 1; i < _choices.Count; i++)
        {
            Assert.That(_choices[i].Y, Is.GreaterThanOrEqualTo(_choices[i - 1].Y));
        }
    }

    [Test]
    public void FullscreenOffersTheScreensShapeAndItsOwnSize()
    {
        Resolutions.Choices(DisplayMode.Fullscreen, new Vector2I(2560, 1440), new Vector2I(2560, 1400), _choices);

        Assert.That(_choices, Does.Contain(new Vector2I(1920, 1080)));
        Assert.That(_choices, Does.Contain(new Vector2I(1366, 768)));
        Assert.That(_choices, Does.Not.Contain(new Vector2I(1920, 1200)));
        Assert.That(_choices[^1], Is.EqualTo(new Vector2I(2560, 1440)));
    }

    [Test]
    public void UltrawideFullscreenOffersOnlyTheScreensSize()
    {
        Resolutions.Choices(DisplayMode.Borderless, new Vector2I(3440, 1440), new Vector2I(3440, 1400), _choices);

        Assert.That(_choices, Is.EqualTo(new[] { new Vector2I(3440, 1440) }));
    }

    [Test]
    public void NothingChosenTakesTheLargest()
    {
        Resolutions.Choices(DisplayMode.Fullscreen, new Vector2I(1920, 1080), new Vector2I(1920, 1040), _choices);

        Assert.That(Resolutions.Nearest(Vector2I.Zero, _choices), Is.EqualTo(new Vector2I(1920, 1080)));
    }

    /// <summary>Saved on a bigger screen: the closest the new one offers.</summary>
    [Test]
    public void ChoiceFromAnotherScreenTakesTheNearest()
    {
        Resolutions.Choices(DisplayMode.Windowed, new Vector2I(1920, 1080), new Vector2I(1920, 1040), _choices);

        Assert.That(Resolutions.Nearest(new Vector2I(2560, 1440), _choices), Is.EqualTo(new Vector2I(1600, 900)));
    }

    [Test]
    public void ResolutionScalesTheWorldToTheScreen()
    {
        var screen = new Vector2I(2560, 1440);

        Assert.That(Resolutions.Scale3D(new Vector2I(1920, 1080), screen, 1f), Is.EqualTo(0.75f));
        Assert.That(Resolutions.Scale3D(new Vector2I(1920, 1080), screen, 0.5f), Is.EqualTo(0.375f));
        Assert.That(Resolutions.Scale3D(screen, screen, 1f), Is.EqualTo(1f));
        Assert.That(Resolutions.Scale3D(new Vector2I(1280, 720), new Vector2I(3840, 2160), 0.5f),
            Is.EqualTo(Resolutions.MinScale));
    }
}
