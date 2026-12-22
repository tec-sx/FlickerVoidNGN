using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Skinning;

/// <summary>
/// The push constants of Skinning.hlsl, for one mesh part: the buffer its bind pose and skin lie in and where its positions, attributes
/// and skin start there, the frame's joints and where the pose's joints and scales start in them, the buffer the posed vertices are
/// written to and where its positions and attributes start, how many vertices the part has, how many joints its skin names and how many
/// of them blend, its method, where a mixed part's blends and its morph moves start, where the pose's morph weights start in the joints,
/// and the part's first vertex in the mesh. 72 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SkinningConstants
{
    public uint Source;
    public uint SourcePositions;
    public uint SourceAttributes;
    public uint Skin;
    public uint Joints;
    public uint JointsOffset;
    public uint ScalesOffset;
    public uint Output;
    public uint OutputPositions;
    public uint OutputAttributes;
    public uint VertexCount;
    public uint Influences;
    public uint MaxWeights;
    public uint Method;
    public uint BlendsOffset;
    public uint MorphsOffset;
    public uint MorphWeightsOffset;
    public uint FirstVertex;
}
