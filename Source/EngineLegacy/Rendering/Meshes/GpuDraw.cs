using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// A draw's record in the frame buffer, which Shaders/Draw.hlsl reads by the draw's number: where its mesh stands this frame
/// and the frame before, its vertices then and now, its looks, its outline's color (none when transparent), its
/// <see cref="Extraction.MeshFlags"/>, its indices, for rays to find a hit triangle's corners, and the centre of its box with how
/// wholly it takes that depth for the depth tone (<see cref="ObjectDepth"/>), and for a batch's part its copies' smallest and
/// largest size as two halves; for a gathering of instanced skins, its part's skin (the buffer, then its influences, method and
/// most weights a byte or two each, and where a mixed part's blends start), where its copies start among the frame's, and where
/// its part's morph moves start in the skin, None for none. 240 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct GpuDraw(
    Matrix4x4 World,
    Matrix4x4 PreviousWorld,
    Vector4 BaseColor,
    Vector4 OutlineColor,
    uint Vertices,
    uint PreviousVertices,
    uint Texture,
    uint Sampler,
    uint Material,
    uint Flags,
    uint Indices,
    uint Scales,
    Vector3 Center,
    float Wholeness,
    uint Skin,
    uint SkinShape,
    uint BlendsOffset,
    uint FirstCopy,
    uint Morphs,
    Vector3 EndPadding);
