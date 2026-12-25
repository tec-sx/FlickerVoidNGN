using System;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>A rectangle of a ground's samples, its last column and row inside it.</summary>
internal struct SampleArea
{
    public static readonly SampleArea Empty = new SampleArea(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);

    public int FirstX;
    public int FirstZ;
    public int LastX;
    public int LastZ;

    public SampleArea(int firstX, int firstZ, int lastX, int lastZ)
    {
        FirstX = firstX;
        FirstZ = firstZ;
        LastX = lastX;
        LastZ = lastZ;
    }

    public readonly bool IsEmpty
    {
        get
        {
            return FirstX > LastX || FirstZ > LastZ;
        }
    }

    public void Include(int firstX, int firstZ, int lastX, int lastZ)
    {
        FirstX = Math.Min(FirstX, firstX);
        FirstZ = Math.Min(FirstZ, firstZ);
        LastX = Math.Max(LastX, lastX);
        LastZ = Math.Max(LastZ, lastZ);
    }

    /// <summary>The part of the area among the first so many samples a side.</summary>
    public readonly SampleArea Clip(int samplesX, int samplesZ)
    {
        int firstX = Math.Max(FirstX, 0);
        int firstZ = Math.Max(FirstZ, 0);
        int lastX = Math.Min(LastX, samplesX - 1);
        int lastZ = Math.Min(LastZ, samplesZ - 1);
        return new SampleArea(firstX, firstZ, lastX, lastZ);
    }
}
