using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Skinning;

/// <summary>
/// The push constants of Skinning.hlsl: the bind pose's positions, the part's skin, the frame's joints with where the pose's joints
/// and scales start in them, the posed positions written, how many vertices the part has, how many joints its skin names and how
/// many of them blend, its method, where a mixed part's blends and its morph moves start in the skin, where the pose's morph
/// weights start in the joints, the bind pose's and the posed attributes, and the part's first vertex in the mesh. 64 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SkinningConstants
{
    public uint Source;
    public uint Skin;
    public uint Joints;
    public uint JointsOffset;
    public uint ScalesOffset;
    public uint Output;
    public uint VertexCount;
    public uint Influences;
    public uint MaxWeights;
    public uint Method;
    public uint BlendsOffset;
    public uint MorphsOffset;
    public uint MorphWeightsOffset;
    public uint SourceAttributes;
    public uint OutputAttributes;
    public uint FirstVertex;
}
