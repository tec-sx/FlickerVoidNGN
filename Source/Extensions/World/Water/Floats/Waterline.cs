using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Water.Floats;

/// <summary>
/// The rectangle a box lies in the water with, whichever side of it is down, and the plane of the water under it: read at its corners
/// and its middle, so a long hull lies over the waves a short crate climbs.
/// </summary>
internal ref struct Waterline
{
    public const int Points = 5;

    // The corners go round from the back left, the middle is the last.
    private const int Middle = 4;

    /// <summary>Half the sides of the rectangle, level, and half its height.</summary>
    public Vector3 Side;
    public Vector3 Front;
    public float HalfHeight;

    public Vector3 Centre;

    /// <summary>The water's plane and flow, once <see cref="Fit"/> has read them.</summary>
    public Vector3 Surface;
    public Vector3 Normal;
    public Vector3 Flow;
    public float Submerged;
    public Entity Body;

    /// <summary>The rectangle of a box with these half sizes at a place.</summary>
    public Waterline(Vector3 centre, Quaternion rotation, Vector3 half)
    {
        this = default;
        Centre = centre;
        Vector3 x = Vector3.Transform(Vector3.UnitX * half.X, rotation);
        Vector3 y = Vector3.Transform(Vector3.UnitY * half.Y, rotation);
        Vector3 z = Vector3.Transform(Vector3.UnitZ * half.Z, rotation);
        HalfHeight = MathF.Abs(x.Y) + MathF.Abs(y.Y) + MathF.Abs(z.Y);
        float upX = MathF.Abs(x.Y) / half.X;
        float upY = MathF.Abs(y.Y) / half.Y;
        float upZ = MathF.Abs(z.Y) / half.Z;
        Side = x;
        Front = z;
        if (upX > upY && upX > upZ)
        {
            Side = y;
        }
        else if (upZ > upY)
        {
            Front = y;
        }

        Side.Y = 0;
        Front.Y = 0;
    }

    /// <summary>The rectangle's shorter side: waves shorter than twice this pass under it unfelt.</summary>
    public float Least
    {
        get
        {
            return 2 * MathF.Min(Side.Length(), Front.Length());
        }
    }

    public void WritePoints(Span<Vector3> points)
    {
        points[0] = Centre - Side - Front;
        points[1] = Centre + Side - Front;
        points[2] = Centre + Side + Front;
        points[3] = Centre - Side + Front;
        points[Middle] = Centre;
    }

    /// <summary>Lays the plane through the samples, where a dry corner counts as at the mean of the wet ones; false when none is wet.</summary>
    public bool Fit(ReadOnlySpan<WaterSample> samples)
    {
        float mean = 0;
        int wet = 0;
        for (int i = 0; i < Points; i++)
        {
            if (samples[i].Depth > 0)
            {
                mean += samples[i].Height;
                Flow += samples[i].Velocity;
                Body = samples[i].Body;
                wet++;
            }
        }

        if (wet == 0)
        {
            return false;
        }

        mean /= wet;
        Flow /= wet;
        Span<float> heights = stackalloc float[Points];
        float bottom = Centre.Y - HalfHeight;
        for (int i = 0; i < Points; i++)
        {
            bool isWet = samples[i].Depth > 0;
            heights[i] = isWet ? samples[i].Height : mean;
            if (isWet)
            {
                Submerged += Math.Clamp((heights[i] - bottom) / (2 * HalfHeight), 0, 1) / Points;
            }
        }

        float corners = (heights[0] + heights[1] + heights[2] + heights[3]) / 4;
        float overSide = (heights[1] + heights[2] - heights[0] - heights[3]) / 4;
        float overFront = (heights[2] + heights[3] - heights[0] - heights[1]) / 4;
        Surface = new Vector3(Centre.X, (corners + heights[Middle]) / 2, Centre.Z);
        Vector3 along = Side + new Vector3(0, overSide, 0);
        Vector3 forth = Front + new Vector3(0, overFront, 0);
        Vector3 normal = Vector3.Cross(forth, along);
        if (normal.Y < 0)
        {
            normal = -normal;
        }

        Normal = Finite.Is(normal) && normal.LengthSquared() > 1e-12f ? Vector3.Normalize(normal) : Vector3.UnitY;
        return true;
    }
}
