using System.Numerics;

using Straylight.Engine.Managers.Graphics.Buffers;

namespace Straylight.Engine.Managers.Graphics.Rendering.Probes;

/// <summary>The probes a frame lights with: the box they fill, how many stand along each side, and the buffer that holds them.</summary>
internal struct ProbeGrid
{
    public Vector3 Min;
    public Vector3 Size;
    public int CountX;
    public int CountY;
    public int CountZ;
    public GpuBuffer? Buffer;

    public ProbeGrid(Vector3 center, Vector3 size, int countX, int countY, int countZ)
    {
        Min = center - (size / 2);
        Size = size;
        CountX = countX;
        CountY = countY;
        CountZ = countZ;
        Buffer = null;
    }

    public readonly int Count
    {
        get { return CountX * CountY * CountZ; }
    }

    /// <summary>Whether the other fills the same box with as many probes.</summary>
    public readonly bool Matches(in ProbeGrid other)
    {
        return Min == other.Min && Size == other.Size && CountX == other.CountX && CountY == other.CountY && CountZ == other.CountZ;
    }
}
