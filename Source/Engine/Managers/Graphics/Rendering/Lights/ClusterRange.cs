using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>Where a cluster's lights start among the cluster indices, and how many there are, as Clusters.hlsl reads them.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct ClusterRange
{
    public uint Offset;
    public uint Count;

    public ClusterRange(uint offset, uint count)
    {
        Offset = offset;
        Count = count;
    }
}
