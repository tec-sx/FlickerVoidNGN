using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Cameras;

namespace Straylight.Engine.Graphics.Rendering.Lights;

/// <summary>
/// The push constants of LightCull.hlsl: the frame buffer holding the lights and the decals, the cluster buffer written, how many
/// are listed in it, the camera's slicing and extents, and the view matrix's columns, which turn a place into view space.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LightCullConstants
{
    public uint Frame;
    public uint Output;
    public uint Count;
    public uint Logarithmic;
    public float Near;
    public float Far;
    public Vector2 Extent;
    public Vector4 ViewX;
    public Vector4 ViewY;
    public Vector4 ViewZ;

    /// <summary>What lists that many lights or decals of the frame in the clusters of its view.</summary>
    public static LightCullConstants Of(RenderContext context, GpuBuffer clusters, int count)
    {
        CameraProjection lens = context.Camera.Projection;
        CameraView view = context.View;
        ClusterSlicing slicing = ClusterSlicing.Of(lens);
        Matrix4x4 matrix = view.View;
        LightCullConstants constants = new LightCullConstants();
        constants.Frame = context.FrameBuffer;
        constants.Output = clusters.BindlessIndex;
        constants.Count = (uint)count;
        constants.Logarithmic = 0;
        if (slicing.Logarithmic)
        {
            constants.Logarithmic = 1;
        }

        constants.Near = lens.NearPlane;
        constants.Far = lens.FarPlane;
        constants.Extent = new Vector2(1 / view.Projection.M11, 1 / view.Projection.M22);
        constants.ViewX = new Vector4(matrix.M11, matrix.M21, matrix.M31, matrix.M41);
        constants.ViewY = new Vector4(matrix.M12, matrix.M22, matrix.M32, matrix.M42);
        constants.ViewZ = new Vector4(matrix.M13, matrix.M23, matrix.M33, matrix.M43);
        return constants;
    }
}
