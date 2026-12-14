namespace Straylight.Engine.Managers.Graphics.AccelerationStructures;

/// <summary>
/// The size of the triangles a bottom-level acceleration structure holds, and whether it can be refitted to new vertex positions,
/// as posed meshes are each frame.
/// </summary>
public struct BottomLevelDescription
{
    public int VertexCount;
    public int IndexCount;
    public bool Refittable;

    /// <summary>Shown in debuggers and validation messages.</summary>
    public string? Name;

    public BottomLevelDescription(int vertexCount, int indexCount, bool refittable = false)
    {
        VertexCount = vertexCount;
        IndexCount = indexCount;
        Refittable = refittable;
    }
}
