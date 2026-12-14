using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>
/// An instanced skin's record among the frame's skinned copies, which SkinnedCopy.hlsl reads: where its mesh stands now and stood
/// in the frame before, each as the first three columns of the matrix's four rows, then where its joints, scales and morph weights
/// are in the frame's joints now and in the frame before, in bytes, <see cref="JointBuffers.None"/> for none. 120 bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuSkinnedCopy
{
    public const int Size = 120;

    public Vector3 World0;
    public Vector3 World1;
    public Vector3 World2;
    public Vector3 World3;
    public Vector3 Previous0;
    public Vector3 Previous1;
    public Vector3 Previous2;
    public Vector3 Previous3;
    public uint Joints;
    public uint PreviousJoints;
    public uint Scales;
    public uint PreviousScales;
    public uint Morphs;
    public uint PreviousMorphs;

    /// <summary>Sets where the copy stands now and stood the frame before.</summary>
    public void Place(in Matrix4x4 world, in Matrix4x4 previous)
    {
        World0 = new Vector3(world.M11, world.M12, world.M13);
        World1 = new Vector3(world.M21, world.M22, world.M23);
        World2 = new Vector3(world.M31, world.M32, world.M33);
        World3 = new Vector3(world.M41, world.M42, world.M43);
        Previous0 = new Vector3(previous.M11, previous.M12, previous.M13);
        Previous1 = new Vector3(previous.M21, previous.M22, previous.M23);
        Previous2 = new Vector3(previous.M31, previous.M32, previous.M33);
        Previous3 = new Vector3(previous.M41, previous.M42, previous.M43);
    }
}
