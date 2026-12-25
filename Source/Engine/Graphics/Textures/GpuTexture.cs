using System;

using Silk.NET.Vulkan;

using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Vulkan;

namespace Straylight.Engine.Graphics.Textures;

/// <summary>
/// A texture on the GPU: a 2D Vulkan image with its own memory unless something else owns it, one view of every mip level, and a
/// view of the top level shaders write to when it has <see cref="TextureUsage.ShaderWrite"/>.
/// </summary>
public sealed unsafe class GpuTexture : IDisposable
{
    public readonly TextureDescription Description;

    /// <summary>Where shaders find it; <see cref="Resources.BindlessIndex.None"/> unless shaders read or write it.</summary>
    public readonly uint BindlessIndex;

    internal readonly Image Handle;

    /// <summary>The memory the image is in, when it owns its image; its own from the first byte for one another API is handed.</summary>
    internal DeviceMemory Memory => _memory.Memory;

    internal readonly long MemorySize;
    internal readonly ImageView View;

    /// <summary>The top level, to draw into; <see cref="View"/> itself for a texture of one level.</summary>
    internal readonly ImageView TargetView;

    /// <summary>The top level, for shader writes; default when the texture has no <see cref="TextureUsage.ShaderWrite"/>.</summary>
    internal readonly ImageView StorageView;

    internal readonly ImageAspectFlags Aspect;

    /// <summary>The state the last recorded barrier left it in.</summary>
    internal ResourceState State;

    private readonly GraphicsDevice _device;
    private readonly VulkanMemoryRange _memory;
    private readonly bool _ownsImage;
    private bool _disposed;

    internal GpuTexture(GraphicsDevice device, in TextureDescription description, ImageUsageFlags extraUsage)
        : this(device, description, extraUsage, 0)
    {
    }

    /// <summary>With <paramref name="exportTypes"/>, its memory is its own allocation and can be exported as those kinds of handle.</summary>
    internal GpuTexture(GraphicsDevice device, in TextureDescription description, ImageUsageFlags extraUsage, ExternalMemoryHandleTypeFlags exportTypes)
    {
        _device = device;
        Description = description;
        Vk vk = device.Vk;

        ExternalMemoryImageCreateInfo external = new ExternalMemoryImageCreateInfo();
        external.SType = StructureType.ExternalMemoryImageCreateInfo;
        external.HandleTypes = exportTypes;
        ImageCreateInfo info = new ImageCreateInfo();
        info.SType = StructureType.ImageCreateInfo;
        info.ImageType = ImageType.Type2D;
        info.Format = description.Format.ToVulkan();
        info.Extent = new Extent3D((uint)description.Width, (uint)description.Height, 1);
        info.MipLevels = (uint)description.MipLevels;
        info.ArrayLayers = 1;
        info.Samples = SampleCountFlags.Count1Bit;
        if (description.Samples == 4)
        {
            info.Samples = SampleCountFlags.Count4Bit;
        }

        info.Tiling = ImageTiling.Optimal;
        info.Usage = GetUsage(description.Usage) | extraUsage;
        info.SharingMode = SharingMode.Exclusive;
        info.InitialLayout = ImageLayout.Undefined;
        if (exportTypes != 0)
        {
            info.PNext = &external;
        }

        Image image;
        VulkanResult.Check(vk.CreateImage(device.Handle, &info, null, out image));
        Handle = image;
        _ownsImage = true;

        // A driver may want a texture it draws into alone in its memory, to compress it.
        MemoryDedicatedRequirements alone = new MemoryDedicatedRequirements();
        alone.SType = StructureType.MemoryDedicatedRequirements;
        MemoryRequirements2 asked = new MemoryRequirements2();
        asked.SType = StructureType.MemoryRequirements2;
        asked.PNext = &alone;
        ImageMemoryRequirementsInfo2 of = new ImageMemoryRequirementsInfo2();
        of.SType = StructureType.ImageMemoryRequirementsInfo2;
        of.Image = image;
        vk.GetImageMemoryRequirements2(device.Handle, &of, &asked);
        MemoryRequirements requirements = asked.MemoryRequirements;
        MemoryDedicatedAllocateInfo dedicated = new MemoryDedicatedAllocateInfo();
        dedicated.SType = StructureType.MemoryDedicatedAllocateInfo;
        dedicated.Image = image;
        ExportMemoryAllocateInfo export = new ExportMemoryAllocateInfo();
        export.SType = StructureType.ExportMemoryAllocateInfo;
        export.PNext = &dedicated;
        export.HandleTypes = exportTypes;
        if (exportTypes != 0)
        {
            _memory = device.Memory.TakeOwn(in requirements, MemoryPropertyFlags.DeviceLocalBit, &export);
        }
        else if (alone.PrefersDedicatedAllocation || alone.RequiresDedicatedAllocation)
        {
            _memory = device.Memory.TakeOwn(in requirements, MemoryPropertyFlags.DeviceLocalBit, &dedicated);
        }
        else
        {
            _memory = device.Memory.Take(in requirements, MemoryPropertyFlags.DeviceLocalBit, 0, true);
        }

        MemorySize = (long)requirements.Size;
        VulkanResult.Check(vk.BindImageMemory(device.Handle, image, _memory.Memory, _memory.Start));

        Aspect = description.Format.GetAspect();
        View = CreateView(description.MipLevels);
        TargetView = View;
        if (description.MipLevels > 1 && (description.Usage & TextureUsage.RenderTarget) != 0)
        {
            TargetView = CreateView(1);
        }

        bool read = (description.Usage & TextureUsage.ShaderRead) != 0;
        bool write = (description.Usage & TextureUsage.ShaderWrite) != 0;
        if (read || write)
        {
            BindlessIndex = (uint)device.Bindless.Resources.Allocate();
        }

        if (read)
        {
            device.Bindless.WriteTexture(BindlessIndex, View);
        }

        if (write)
        {
            StorageView = CreateView(1);
            device.Bindless.WriteStorageImage(BindlessIndex, StorageView);
        }

        device.SetName(ObjectType.Image, image.Handle, description.Name);
    }

    /// <summary>Wraps an image something else owns, such as a swapchain back buffer; disposing it destroys only its view.</summary>
    internal GpuTexture(GraphicsDevice device, in TextureDescription description, Image image)
    {
        _device = device;
        Description = description;
        Handle = image;
        Aspect = description.Format.GetAspect();
        View = CreateView(1);
        TargetView = View;
        device.SetName(ObjectType.Image, image.Handle, description.Name);
    }

    /// <summary>Lets go of the image once the GPU has finished what was submitted before.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        GraphicsDevice device = _device;
        device.ReleaseLater(ReleaseKind.ImageView, View.Handle);
        if (TargetView.Handle != View.Handle)
        {
            device.ReleaseLater(ReleaseKind.ImageView, TargetView.Handle);
        }

        if (StorageView.Handle != 0)
        {
            device.ReleaseLater(ReleaseKind.ImageView, StorageView.Handle);
        }

        if (_ownsImage)
        {
            device.ReleaseLater(ReleaseKind.Image, Handle.Handle);
            device.ReleaseLater(ReleaseKind.Memory, (ulong)_memory.Row);
        }

        if (BindlessIndex != Resources.BindlessIndex.None)
        {
            device.ReleaseLater(ReleaseKind.ResourceSlot, BindlessIndex);
        }
    }

    private ImageView CreateView(int mipLevels)
    {
        ImageViewCreateInfo info = new ImageViewCreateInfo();
        info.SType = StructureType.ImageViewCreateInfo;
        info.Image = Handle;
        info.ViewType = ImageViewType.Type2D;
        info.Format = Description.Format.ToVulkan();
        info.SubresourceRange = new ImageSubresourceRange(Aspect, 0, (uint)mipLevels, 0, 1);
        ImageView view;
        VulkanResult.Check(_device.Vk.CreateImageView(_device.Handle, &info, null, out view));
        return view;
    }

    private static ImageUsageFlags GetUsage(TextureUsage usage)
    {
        ImageUsageFlags flags = 0;
        if ((usage & TextureUsage.ShaderRead) != 0)
        {
            flags |= ImageUsageFlags.SampledBit;
        }

        if ((usage & TextureUsage.ShaderWrite) != 0)
        {
            flags |= ImageUsageFlags.StorageBit;
        }

        if ((usage & TextureUsage.RenderTarget) != 0)
        {
            flags |= ImageUsageFlags.ColorAttachmentBit;
        }

        if ((usage & TextureUsage.DepthStencil) != 0)
        {
            flags |= ImageUsageFlags.DepthStencilAttachmentBit;
        }

        if ((usage & TextureUsage.CopySource) != 0)
        {
            flags |= ImageUsageFlags.TransferSrcBit;
        }

        if ((usage & TextureUsage.CopyDestination) != 0)
        {
            flags |= ImageUsageFlags.TransferDstBit;
        }

        return flags;
    }
}

