using System.Numerics;

namespace Straylight.Extensions.Architect.Making;

/// <summary>A straight piece a railing runs along, in the building's space: where it stands, how high its top bar is over that, and how far its posts go down below it.</summary>
public struct RailLine
{
    public Vector3 From;
    public Vector3 To;
    public float Height;
    public float Drop;

    public RailLine(Vector3 from, Vector3 to, float height, float drop)
    {
        From = from;
        To = to;
        Height = height;
        Drop = drop;
    }
}
