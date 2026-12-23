using System;
using System.Numerics;

namespace Straylight.Engine.Graphics.Meshes;

/// <summary>
/// A mesh as it is handed to the table: the positions in a stream of their own, the rest of each vertex beside them, the indices
/// of every part's triangles (wound clockwise seen from the front) and the parts. Levels of detail are optional: the parts each
/// level draws, by number, one level after another, and where each level's run starts with one more start after the last; none
/// is one level drawing every part.
/// </summary>
public ref struct MeshData
{
    public ReadOnlySpan<Vector3> Positions;
    public ReadOnlySpan<VertexAttributes> Attributes;

    /// <summary>How each vertex goes along when the mesh sways, one a vertex; empty for a mesh that never does.</summary>
    public ReadOnlySpan<VertexSway> Sway;
    public ReadOnlySpan<uint> Indices;
    public ReadOnlySpan<MeshPart> Parts;
    public ReadOnlySpan<int> LevelParts;
    public ReadOnlySpan<int> LevelStarts;
}
