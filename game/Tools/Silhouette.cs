using System;
using System.Globalization;
using System.Text;

using Godot;

namespace Game.Tools;

/// <summary>
/// A flat shape from triangles: which cells of a grid they cover, and those cells as SVG, one white rectangle per run
/// of covered cells in a row. Bakes the weapon icons from the models (<see cref="WeaponIconBaker"/>).
/// </summary>
public static class Silhouette
{
    /// <summary>
    /// The cells of a <paramref name="columns"/> by <paramref name="rows"/> grid whose centers lie in any of
    /// <paramref name="triangles"/> (three corners each, in cells, y down), row by row.
    /// </summary>
    public static bool[] Cover(ReadOnlySpan<Vector2> triangles, int columns, int rows)
    {
        var cells = new bool[columns * rows];
        for (var i = 0; i + 2 < triangles.Length; i += 3)
        {
            Fill(cells, columns, rows, triangles[i], triangles[i + 1], triangles[i + 2]);
        }

        return cells;
    }

    /// <summary>
    /// SVG shapes drawing the covered <paramref name="cells"/>, each <paramref name="cellSize"/> wide, from
    /// <paramref name="origin"/>.
    /// </summary>
    public static string ToSvg(bool[] cells, int columns, int rows, float cellSize, Vector2 origin)
    {
        var path = new StringBuilder();
        for (var row = 0; row < rows; row++)
        {
            var column = 0;
            while (column < columns)
            {
                if (!cells[row * columns + column])
                {
                    column++;
                    continue;
                }

                var start = column;
                while (column < columns && cells[row * columns + column])
                {
                    column++;
                }

                path.Append('M').Append(Number(origin.X + start * cellSize)).Append(' ')
                    .Append(Number(origin.Y + row * cellSize)).Append('h')
                    .Append(Number((column - start) * cellSize)).Append('v').Append(Number(cellSize))
                    .Append('h').Append(Number(-(column - start) * cellSize)).Append('z');
            }
        }

        return path.Length == 0 ? string.Empty : "<path d='" + path + "' fill='#fff'/>";
    }

    private static void Fill(bool[] cells, int columns, int rows, Vector2 a, Vector2 b, Vector2 c)
    {
        var area = Cross(b - a, c - a);
        if (Mathf.IsZeroApprox(area))
        {
            return;
        }

        var left = Math.Max((int)Mathf.Floor(Mathf.Min(a.X, Mathf.Min(b.X, c.X))), 0);
        var right = Math.Min((int)Mathf.Ceil(Mathf.Max(a.X, Mathf.Max(b.X, c.X))), columns - 1);
        var top = Math.Max((int)Mathf.Floor(Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y))), 0);
        var bottom = Math.Min((int)Mathf.Ceil(Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y))), rows - 1);
        for (var row = top; row <= bottom; row++)
        {
            for (var column = left; column <= right; column++)
            {
                var point = new Vector2(column + 0.5f, row + 0.5f);
                var ab = Cross(b - a, point - a) * Mathf.Sign(area);
                var bc = Cross(c - b, point - b) * Mathf.Sign(area);
                var ca = Cross(a - c, point - c) * Mathf.Sign(area);
                if (ab >= 0f && bc >= 0f && ca >= 0f)
                {
                    cells[row * columns + column] = true;
                }
            }
        }
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
