using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.EngineLegacy.Rendering.Meshes;

/// <summary>
/// An instanced skin's record among the frame's skinned copies (Shaders/SkinnedCopy.hlsl): where its mesh stands now and stood in
/// the frame before, each as the first three columns of the matrix's four rows, then where its joints, scales and morph weights
/// are in the frame's joint buffers now and in the frame before, in bytes, <see cref="JointBuffers.None"/> for none. 120 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct GpuSkinnedCopy(
    Vector3 World0,
    Vector3 World1,
    Vector3 World2,
    Vector3 World3,
    Vector3 Previous0,
    Vector3 Previous1,
    Vector3 Previous2,
    Vector3 Previous3,
    uint Joints,
    uint PreviousJoints,
    uint Scales,
    uint PreviousScales,
    uint Morphs,
    uint PreviousMorphs)
{
    /// <summary>The copy of a mesh at <paramref name="world"/>, posed at <paramref name="now"/>, and before at <paramref name="before"/> if it was posed then.</summary>
    public static GpuSkinnedCopy Create(in Matrix4x4 world, in Matrix4x4 previousWorld, SkinOffsets now, SkinOffsets? before)
    {
        uint previousJoints = JointBuffers.None;
        uint previousScales = JointBuffers.None;
        uint previousMorphs = JointBuffers.None;
        if (before is { } offsets)
        {
            previousJoints = offsets.Joints;
            previousScales = offsets.Scales;
            previousMorphs = offsets.Morphs;
        }

        return new GpuSkinnedCopy(
            new Vector3(world.M11, world.M12, world.M13),
            new Vector3(world.M21, world.M22, world.M23),
            new Vector3(world.M31, world.M32, world.M33),
            world.Translation,
            new Vector3(previousWorld.M11, previousWorld.M12, previousWorld.M13),
            new Vector3(previousWorld.M21, previousWorld.M22, previousWorld.M23),
            new Vector3(previousWorld.M31, previousWorld.M32, previousWorld.M33),
            previousWorld.Translation,
            now.Joints,
            previousJoints,
            now.Scales,
            previousScales,
            now.Morphs,
            previousMorphs);
    }
}
