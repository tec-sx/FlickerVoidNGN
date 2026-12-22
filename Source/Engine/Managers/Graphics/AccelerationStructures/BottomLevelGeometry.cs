using Straylight.Engine.Managers.Graphics.Buffers;

namespace Straylight.Engine.Managers.Graphics.AccelerationStructures;

/// <summary>
/// The triangles a bottom-level acceleration structure is built from: vertices with a float3 position at their start, from
/// <see cref="FirstVertexByte"/> on every <see cref="VertexStride"/> bytes, and 32-bit indices, three a triangle, from <see cref="FirstIndex"/> on, such as one part's
/// run in a mesh's index buffer; the indices count vertices from the first. Both buffers need
/// <see cref="BufferUsage.AccelerationStructureInput"/>.
/// </summary>
public struct BottomLevelGeometry
{
    public GpuBuffer Vertices;
    public int VertexCount;
    public int VertexStride;
    public long FirstVertexByte;
    public GpuBuffer Indices;
    public int IndexCount;
    public int FirstIndex;

    public BottomLevelGeometry(GpuBuffer vertices, int vertexCount, int vertexStride, GpuBuffer indices, int indexCount)
    {
        Vertices = vertices;
        VertexCount = vertexCount;
        VertexStride = vertexStride;
        Indices = indices;
        IndexCount = indexCount;
        FirstIndex = 0;
        FirstVertexByte = 0;
    }
}
