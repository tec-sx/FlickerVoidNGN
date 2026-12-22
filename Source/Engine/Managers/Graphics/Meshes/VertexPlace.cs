using Straylight.Engine.Managers.Graphics.Buffers;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>
/// Where a draw reads its vertices: the buffer, and the bytes in it at which the positions, those of the frame before and the rest of
/// each vertex start. A posed part's are its pose's, the rest its mesh's own, whose positions were the same the frame before.
/// </summary>
public struct VertexPlace
{
    public GpuBuffer? Buffer;
    public uint Positions;
    public uint PreviousPositions;
    public uint Attributes;
}
