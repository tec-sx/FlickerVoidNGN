using System.Runtime.CompilerServices;

using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Commands;

namespace Straylight.Engine.Managers.Graphics.Vulkan;

/// <summary>The image layout, pipeline stages and memory accesses each <see cref="ResourceState"/> stands for.</summary>
internal readonly struct VulkanResourceStates
{
    private const PipelineStageFlags2 ShaderStages = PipelineStageFlags2.VertexShaderBit | PipelineStageFlags2.FragmentShaderBit | PipelineStageFlags2.ComputeShaderBit;
    private const PipelineStageFlags2 DepthStages = PipelineStageFlags2.EarlyFragmentTestsBit | PipelineStageFlags2.LateFragmentTestsBit;

    /// <summary>One row per state, read by the state's number, so a barrier looks its two states up without branching.</summary>
    private static readonly VulkanResourceStates[] Table = CreateTable();

    public readonly ImageLayout Layout;
    public readonly PipelineStageFlags2 Stages;
    public readonly AccessFlags2 Access;

    public VulkanResourceStates(ImageLayout layout, PipelineStageFlags2 stages, AccessFlags2 access)
    {
        Layout = layout;
        Stages = stages;
        Access = access;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static VulkanResourceStates For(ResourceState state)
    {
        return Table[(int)state];
    }

    private static VulkanResourceStates[] CreateTable()
    {
        VulkanResourceStates[] table = new VulkanResourceStates[(int)ResourceState.Present + 1];
        table[(int)ResourceState.Undefined] = new VulkanResourceStates(ImageLayout.Undefined, PipelineStageFlags2.None, AccessFlags2.None);
        table[(int)ResourceState.CopySource] = new VulkanResourceStates(ImageLayout.TransferSrcOptimal, PipelineStageFlags2.AllTransferBit, AccessFlags2.TransferReadBit);
        table[(int)ResourceState.CopyDestination] = new VulkanResourceStates(ImageLayout.TransferDstOptimal, PipelineStageFlags2.AllTransferBit, AccessFlags2.TransferWriteBit);
        table[(int)ResourceState.ShaderRead] = new VulkanResourceStates(ImageLayout.ShaderReadOnlyOptimal, ShaderStages, AccessFlags2.ShaderReadBit);
        table[(int)ResourceState.ShaderWrite] = new VulkanResourceStates(ImageLayout.General, ShaderStages, AccessFlags2.ShaderStorageReadBit | AccessFlags2.ShaderStorageWriteBit);
        table[(int)ResourceState.RenderTarget] = new VulkanResourceStates(ImageLayout.ColorAttachmentOptimal, PipelineStageFlags2.ColorAttachmentOutputBit, AccessFlags2.ColorAttachmentReadBit | AccessFlags2.ColorAttachmentWriteBit);
        table[(int)ResourceState.DepthWrite] = new VulkanResourceStates(ImageLayout.DepthStencilAttachmentOptimal, DepthStages, AccessFlags2.DepthStencilAttachmentReadBit | AccessFlags2.DepthStencilAttachmentWriteBit);
        table[(int)ResourceState.DepthRead] = new VulkanResourceStates(ImageLayout.DepthStencilReadOnlyOptimal, DepthStages | ShaderStages, AccessFlags2.DepthStencilAttachmentReadBit | AccessFlags2.ShaderReadBit);
        table[(int)ResourceState.IndexBuffer] = new VulkanResourceStates(ImageLayout.Undefined, PipelineStageFlags2.IndexInputBit, AccessFlags2.IndexReadBit);
        table[(int)ResourceState.MeshRead] = new VulkanResourceStates(ImageLayout.Undefined, ShaderStages | PipelineStageFlags2.IndexInputBit, AccessFlags2.ShaderReadBit | AccessFlags2.IndexReadBit);
        table[(int)ResourceState.IndirectArgument] = new VulkanResourceStates(ImageLayout.Undefined, PipelineStageFlags2.DrawIndirectBit, AccessFlags2.IndirectCommandReadBit);
        table[(int)ResourceState.Present] = new VulkanResourceStates(ImageLayout.PresentSrcKhr, PipelineStageFlags2.None, AccessFlags2.None);
        return table;
    }
}
