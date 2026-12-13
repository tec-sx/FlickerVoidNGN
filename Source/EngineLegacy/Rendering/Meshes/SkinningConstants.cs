using System.Runtime.InteropServices;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>The push constants of Shaders/Skinning.hlsl, for one skinned mesh part; offsets are in bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct SkinningConstants(
    uint Source,
    uint Skin,
    uint Joints,
    uint JointsOffset,
    uint ScalesOffset,
    uint Output,
    uint VertexCount,
    uint Influences,
    uint MaxWeights,
    uint Method,
    uint BlendsOffset,
    uint MorphsOffset,
    uint MorphWeightsOffset);
