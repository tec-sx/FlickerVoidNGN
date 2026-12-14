using System.Numerics;

using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>
/// Triangles of a mesh that share a material: a run of its indices, which name vertices of the mesh's whole streams, the run of
/// vertices they name, and the model's own colour and painting for the part, which a material's texture takes the place of.
/// </summary>
public struct MeshPart
{
    public int FirstIndex;
    public int IndexCount;
    public int FirstVertex;
    public int VertexCount;
    public Vector4 BaseColor;
    public TextureHandle Texture;

    public MeshPart(int firstIndex, int indexCount, int firstVertex, int vertexCount)
    {
        FirstIndex = firstIndex;
        IndexCount = indexCount;
        FirstVertex = firstVertex;
        VertexCount = vertexCount;
        BaseColor = Vector4.One;
        Texture = TextureHandle.None;
    }
}
