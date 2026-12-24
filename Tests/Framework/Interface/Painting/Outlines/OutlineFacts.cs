using System.Numerics;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Painting.Tests.Outlines;

/// <summary>What an outline fills, worked out the slow way: by turning round each point along finely cut curves.</summary>
internal static class OutlineFacts
{
    private const int Cuts = 64;

    /// <summary>How many times the contours turn round a point.</summary>
    public static int Turns(Outline outline, Vector2 point)
    {
        int turns = 0;
        ReadOnlySpan<Curve> curves = outline.Curves;
        ReadOnlySpan<Contour> contours = outline.Contours;
        foreach (Contour contour in contours)
        {
            Vector2 last = curves[contour.First + contour.Count - 1].End;
            for (int i = 0; i < contour.Count; i++)
            {
                Curve curve = curves[contour.First + i];
                if (i == 0)
                {
                    turns += Cross(last, curve.Start, point);
                }

                Vector2 from = curve.Start;
                for (int cut = 1; cut <= Cuts; cut++)
                {
                    Vector2 to = curve.GetPoint((float)cut / Cuts);
                    turns += Cross(from, to, point);
                    from = to;
                }
            }
        }

        return turns;
    }

    public static bool Fills(Outline outline, float x, float y)
    {
        int turns = Turns(outline, new Vector2(x, y));
        if (outline.IsEvenOdd)
        {
            return (turns & 1) != 0;
        }

        return turns != 0;
    }

    /// <summary>The area filled, measured along rows a step apart.</summary>
    public static float Area(Outline outline, float step)
    {
        outline.GetBounds(out Vector2 least, out Vector2 most);
        List<(float X, int Turn)> crossings = new List<(float X, int Turn)>();
        float area = 0;
        for (float y = least.Y + (step / 2); y < most.Y; y += step)
        {
            crossings.Clear();
            List<Curve> curves = new List<Curve>(outline.Curves.ToArray());
            foreach (Contour contour in outline.Contours)
            {
                curves.Add(Curve.Line(curves[contour.First + contour.Count - 1].End, curves[contour.First].Start));
            }

            foreach (Curve curve in curves)
            {
                Vector2 from = curve.Start;
                for (int cut = 1; cut <= Cuts; cut++)
                {
                    Vector2 to = curve.GetPoint((float)cut / Cuts);
                    if ((from.Y <= y) != (to.Y <= y))
                    {
                        float x = from.X + ((to.X - from.X) * (y - from.Y) / (to.Y - from.Y));
                        crossings.Add((x, from.Y <= y ? 1 : -1));
                    }

                    from = to;
                }
            }

            crossings.Sort((left, right) => left.X.CompareTo(right.X));
            int turns = 0;
            for (int i = 0; i + 1 < crossings.Count; i++)
            {
                turns += crossings[i].Turn;
                if (turns != 0)
                {
                    area += (crossings[i + 1].X - crossings[i].X) * step;
                }
            }
        }

        return area;
    }

    private static int Cross(Vector2 from, Vector2 to, Vector2 point)
    {
        float side = ((to.X - from.X) * (point.Y - from.Y)) - ((point.X - from.X) * (to.Y - from.Y));
        if (from.Y <= point.Y && to.Y > point.Y && side > 0)
        {
            return 1;
        }

        if (from.Y > point.Y && to.Y <= point.Y && side < 0)
        {
            return -1;
        }

        return 0;
    }
}
