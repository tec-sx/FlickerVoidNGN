using Straylight.Engine.Graphics.Buffers;

namespace Straylight.Engine.Graphics.Meshes;

/// <summary>
/// Where a mesh lies on the GPU: one piece of a buffer meshes share, holding its positions (12 bytes a vertex, all that depth, shadows
/// and rays read), the rest of each vertex (<see cref="VertexAttributes"/>, 20 bytes), how it sways where its mesh does (<see cref="VertexSway"/>, 4 bytes), the indices of its parts' triangles, counted from
/// the buffer's start by <see cref="FirstIndex"/>, and its parts' skins. A mesh without vertices has none.
/// </summary>
internal struct MeshPlace
{
    public BufferRange Range;
    public VertexPlace Vertices;
    public int FirstIndex;
    public int VertexCount;
    public int IndexCount;

    /// <summary>A number no other contents of any mesh have, so what was made from these knows when they are replaced.</summary>
    public uint Version;

    public GpuBuffer? Buffer => Range.Buffer;
}
