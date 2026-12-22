using System.Globalization;

using Avalonia;

namespace Straylight.Editor.Viewports;

/// <summary>The pending bevel on a right-angle section, in metres relative to the old edge.</summary>
public readonly struct BevelProfile
{
    public BevelProfile(double width, int segments, bool round)
    {
        Width = width;
        Segments = segments;
        Round = round;
    }

    public double Width { get; }

    public int Segments { get; }

    public bool Round { get; }

    public string Name
    {
        get { return Round ? "Round" : "Straight"; }
    }

    public string Measure
    {
        get { return Width.ToString("0.###", CultureInfo.InvariantCulture) + " m"; }
    }

    public Point PointAt(int row)
    {
        double t = (double)row / Segments;
        double s = 1 - t;
        if (Round)
        {
            // MeshBevel.MakeProfile uses the old corner as its quadratic control point.
            return new Point(-Width * s * s, Width * t * t);
        }

        return new Point(-Width * s, Width * t);
    }
}
