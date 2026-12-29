using Game.Tools;

using Godot;

using NUnit.Framework;

namespace Game.Tests.Tools;

public class SilhouetteTests
{
    [Test]
    public void TrianglesCoverTheCellsWhoseCentersTheyHold()
    {
        // A 2 by 1 rectangle from two triangles, at the top left of a 4 by 2 grid, wound either way.
        var triangles = new[]
        {
            new Vector2(0f, 0f), new Vector2(2f, 0f), new Vector2(2f, 1f),
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(2f, 1f),
        };

        var cells = Silhouette.Cover(triangles, 4, 2);

        Assert.That(cells, Is.EqualTo(new[] { true, true, false, false, false, false, false, false }));
    }

    [Test]
    public void FlatTrianglesCoverNothing()
    {
        var triangles = new[] { new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(2f, 2f) };

        Assert.That(Silhouette.Cover(triangles, 3, 3), Has.None.True);
    }

    [Test]
    public void EachRunOfCellsInARowIsOneRectangle()
    {
        var cells = new[] { true, true, false, true, false, false, false, false };

        var svg = Silhouette.ToSvg(cells, 4, 2, 0.5f, Vector2.Zero);

        Assert.That(svg, Is.EqualTo("<path d='M0 0h1v0.5h-1zM1.5 0h0.5v0.5h-0.5z' fill='#fff'/>"));
        Assert.That(Silhouette.ToSvg(new bool[8], 4, 2, 0.5f, Vector2.Zero), Is.Empty);
    }
}
