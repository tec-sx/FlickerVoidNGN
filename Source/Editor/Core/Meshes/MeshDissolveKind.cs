namespace Straylight.Editor.Core.Meshes;

/// <summary>Which of Blender's dissolves to run on the selection.</summary>
public enum MeshDissolveKind
{
    Points,
    Edges,
    Faces,
    Limited,
    EdgeLoops,
}
