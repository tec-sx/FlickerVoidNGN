using System.Runtime.Intrinsics;

namespace Straylight.Extensions.Boids;

/// <summary>The boids of a flock, one array a field, each longer than the count by a vector so whole vectors can be read to the end.</summary>
internal sealed class BoidRows
{
    public readonly int Count;
    public readonly float[] X;
    public readonly float[] Y;
    public readonly float[] Z;
    public readonly float[] VelocityX;
    public readonly float[] VelocityY;
    public readonly float[] VelocityZ;

    /// <summary>The size of each, as a share of its batch's range.</summary>
    public readonly float[] Scale;

    public BoidRows(int count)
    {
        Count = count;
        int length = count + Vector256<float>.Count;
        X = new float[length];
        Y = new float[length];
        Z = new float[length];
        VelocityX = new float[length];
        VelocityY = new float[length];
        VelocityZ = new float[length];
        Scale = new float[length];
    }
}
