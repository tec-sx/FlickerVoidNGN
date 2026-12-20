namespace Straylight.Editor.Core.Meshes;

/// <summary>What Blender's Delete (X) takes away of the selection.</summary>
public enum MeshDeleteKind
{
    /// <summary>The selected points and every face on them.</summary>
    Points,

    /// <summary>The selected edges, the faces on them and their ends left on no face.</summary>
    Edges,

    /// <summary>The selected faces and the points left on no face.</summary>
    Faces,

    /// <summary>The selected edges and the faces on them; every point stays.</summary>
    OnlyEdgesAndFaces,

    /// <summary>The selected faces; every point stays.</summary>
    OnlyFaces,
}
