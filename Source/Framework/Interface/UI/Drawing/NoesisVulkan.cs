using System;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Interface.UI.Drawing;

/// <summary>
/// Noesis's Vulkan render device. The Linux build of Noesis 4.0.1 exports the device's functions with C++ names, which the managed
/// <c>RenderDeviceVK</c> cannot find, so on Linux they are called by those names and the device is wrapped in its managed proxy.
/// </summary>
internal static unsafe partial class NoesisVulkan
{
    private const string Library = "Noesis";

    public static Noesis.RenderDevice Create(ref Noesis.RenderDeviceVK.InstanceInfo info, bool srgb)
    {
        if (!OperatingSystem.IsLinux())
        {
            return new Noesis.RenderDeviceVK(ref info, srgb);
        }

        nint device;
        fixed (Noesis.RenderDeviceVK.InstanceInfo* pointer = &info)
        {
            device = LinuxCreate(srgb, pointer);
        }

        return (Noesis.RenderDevice)Noesis.BaseComponent.GetProxy(device, true);
    }

    public static void SetCommandBuffer(Noesis.RenderDevice device, ref Noesis.RenderDeviceVK.RecordingInfo info)
    {
        Noesis.RenderDeviceVK? vulkan = device as Noesis.RenderDeviceVK;
        if (vulkan is not null)
        {
            vulkan.SetCommandBuffer(ref info);
            return;
        }

        nint handle = Noesis.BaseComponent.getCPtr(device).Handle;
        fixed (Noesis.RenderDeviceVK.RecordingInfo* pointer = &info)
        {
            LinuxSetCommandBuffer(handle, pointer);
        }
    }

    public static void SetRenderPass(Noesis.RenderDevice device, nint renderPass, uint sampleCount)
    {
        Noesis.RenderDeviceVK? vulkan = device as Noesis.RenderDeviceVK;
        if (vulkan is not null)
        {
            vulkan.SetRenderPass(renderPass, sampleCount);
            return;
        }

        nint handle = Noesis.BaseComponent.getCPtr(device).Handle;
        LinuxSetRenderPass(handle, renderPass, sampleCount);
    }

    /// <summary>Makes the pipelines of every look a view can have in the render pass, so none is made in the frame that first shows it.</summary>
    public static void WarmUpRenderPass(Noesis.RenderDevice device, nint renderPass, uint sampleCount)
    {
        Noesis.RenderDeviceVK? vulkan = device as Noesis.RenderDeviceVK;
        if (vulkan is not null)
        {
            vulkan.WarmUpRenderPass(renderPass, sampleCount);
            return;
        }

        nint handle = Noesis.BaseComponent.getCPtr(device).Handle;
        LinuxWarmUpRenderPass(handle, renderPass, sampleCount);
    }

    [LibraryImport(Library, EntryPoint = "_Z28Noesis_RenderDeviceVK_CreatebPKN9NoesisApp9VKFactory12InstanceInfoE")]
    private static partial nint LinuxCreate([MarshalAs(UnmanagedType.U1)] bool srgb, Noesis.RenderDeviceVK.InstanceInfo* info);

    [LibraryImport(Library, EntryPoint = "_Z38Noesis_RenderDeviceVK_SetCommandBufferPvPKN9NoesisApp9VKFactory13RecordingInfoE")]
    private static partial void LinuxSetCommandBuffer(nint device, Noesis.RenderDeviceVK.RecordingInfo* info);

    [LibraryImport(Library, EntryPoint = "_Z35Noesis_RenderDeviceVK_SetRenderPassPvP14VkRenderPass_Tj")]
    private static partial void LinuxSetRenderPass(nint device, nint renderPass, uint sampleCount);

    [LibraryImport(Library, EntryPoint = "_Z38Noesis_RenderDeviceVK_WarmUpRenderPassPvP14VkRenderPass_Tj")]
    private static partial void LinuxWarmUpRenderPass(nint device, nint renderPass, uint sampleCount);
}
