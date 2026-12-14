using Straylight.Engine.Managers.Graphics.Buffers;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>
/// A mesh's three buffers and where shaders read them: its positions (12 bytes a vertex, all that depth, shadows and rays read),
/// the rest of each vertex (<see cref="VertexAttributes"/>, 20 bytes) and the indices of its parts' triangles. A mesh without
/// triangles has none, and reads the placeholder.
/// </summary>
public struct MeshBuffers
{
    public GpuBuffer? Positions;
    public GpuBuffer? Attributes;
    public GpuBuffer? Indices;
    public uint PositionsIndex;
    public uint AttributesIndex;
    public uint IndicesIndex;
    public int VertexCount;
    public int IndexCount;
}
