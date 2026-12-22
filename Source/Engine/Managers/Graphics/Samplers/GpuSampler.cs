using System;

using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Vulkan;

using VkSamplerAddressMode = Silk.NET.Vulkan.SamplerAddressMode;

namespace Straylight.Engine.Managers.Graphics.Samplers;

/// <summary>A Vulkan sampler in the bindless sampler table.</summary>
public sealed unsafe class GpuSampler : IDisposable
{
    public readonly SamplerDescription Description;

    /// <summary>Where shaders find it, in the sampler table.</summary>
    public readonly uint BindlessIndex;

    /// <summary>The most texels it blends along a slant: what was asked for, held to what the GPU can; 1 filters plainly.</summary>
    public readonly float Anisotropy;

    internal readonly Sampler Handle;

    private readonly GraphicsDevice _device;
    private bool _disposed;

    internal GpuSampler(GraphicsDevice device, in SamplerDescription description)
    {
        _device = device;
        Description = description;
        Filter filter = description.Filter.ToVulkan();
        VkSamplerAddressMode address = description.AddressMode.ToVulkan();

        SamplerCreateInfo info = new SamplerCreateInfo();
        info.SType = StructureType.SamplerCreateInfo;
        info.MagFilter = filter;
        info.MinFilter = filter;
        info.MipmapMode = description.Filter.ToVulkanMipmap();
        info.AddressModeU = address;
        info.AddressModeV = address;
        info.AddressModeW = address;
        info.MipLodBias = description.MipBias;
        Anisotropy = 1;
        float most = Math.Min(description.Anisotropy, device.MaxAnisotropy);
        if (most > 1)
        {
            Anisotropy = most;
            info.AnisotropyEnable = true;
            info.MaxAnisotropy = most;
        }

        info.MaxLod = Vk.LodClampNone;
        Sampler sampler;
        VulkanResult.Check(device.Vk.CreateSampler(device.Handle, &info, null, out sampler));
        Handle = sampler;

        BindlessIndex = (uint)device.Bindless.Samplers.Allocate();
        device.Bindless.WriteSampler(BindlessIndex, sampler);
    }

    /// <summary>Lets go of the sampler once the GPU has finished what was submitted before.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _device.ReleaseLater(ReleaseKind.Sampler, Handle.Handle);
        _device.ReleaseLater(ReleaseKind.SamplerSlot, BindlessIndex);
    }
}

