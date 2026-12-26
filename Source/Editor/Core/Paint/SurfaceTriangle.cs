using System.Numerics;

namespace Straylight.Editor.Core.Paint;

/// <summary>A triangle of what the view shows, in the world (<see cref="SurfacePicker"/>).</summary>
public struct SurfaceTriangle
{
    public Vector3 A;
    public Vector3 B;
    public Vector3 C;

    /// <summary>The way the surface itself faces in the triangle's middle, of length 1.</summary>
    public Vector3 Normal;

    /// <summary>It shows the eye its front, or is drawn from both sides.</summary>
    public bool IsSeen;
}
