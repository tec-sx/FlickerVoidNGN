using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Geometry;

/// <summary>A row of an indirect draw as Vulkan reads it: <c>VkDrawIndexedIndirectCommand</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DrawArguments
{
    public uint IndexCount;
    public uint InstanceCount;
    public uint FirstIndex;
    public int VertexOffset;
    public uint FirstInstance;
}
