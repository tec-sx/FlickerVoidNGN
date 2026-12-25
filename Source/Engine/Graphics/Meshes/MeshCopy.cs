using System.Numerics;

namespace Straylight.Engine.Graphics.Meshes;

/// <summary>
/// A mesh's vertices and the triangles of its finest level, copied from the graphics card (<see cref="MeshTable.Read"/>) for who needs
/// the surface itself, such as a brush that paints on it. A mesh that is gone has none.
/// </summary>
public sealed class MeshCopy
{
    public readonly Vector3[] Positions;
    public readonly VertexAttributes[] Attributes;

    /// <summary>Three a triangle, one part's after another's.</summary>
    public readonly uint[] Indices;

    /// <summary>The numbers of the finest level's parts, in the order of their indices.</summary>
    public readonly int[] Parts;

    /// <summary>Where the indices of each of <see cref="Parts"/> start, with one more start after the last.</summary>
    public readonly int[] Starts;

    /// <summary>The contents it is a copy of; it is old once <see cref="Mesh.Version"/> is another.</summary>
    public readonly uint Version;

    internal MeshCopy(Vector3[] positions, VertexAttributes[] attributes, uint[] indices, int[] parts, int[] starts, uint version)
    {
        Positions = positions;
        Attributes = attributes;
        Indices = indices;
        Parts = parts;
        Starts = starts;
        Version = version;
    }
}
