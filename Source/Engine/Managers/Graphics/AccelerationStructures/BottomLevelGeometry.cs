using Straylight.Engine.Managers.Graphics.Buffers;

namespace Straylight.Engine.Managers.Graphics.AccelerationStructures;

/// <summary>
/// The triangles a bottom-level acceleration structure is built from: vertices with a float3 position at their start, every
/// <see cref="VertexStride"/> bytes, and 32-bit indices, three a triangle. Both buffers need
/// <see cref="BufferUsage.AccelerationStructureInput"/>.
/// </summary>
public struct BottomLevelGeometry
{
    public GpuBuffer Vertices;
    public int VertexCount;
    public int VertexStride;
    public GpuBuffer Indices;
    public int IndexCount;

    public BottomLevelGeometry(GpuBuffer vertices, int vertexCount, int vertexStride, GpuBuffer indices, int indexCount)
    {
        Vertices = vertices;
        VertexCount = vertexCount;
        VertexStride = vertexStride;
        Indices = indices;
        IndexCount = indexCount;
    }
}
