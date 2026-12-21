using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

using Microsoft.Extensions.Logging;

using Silk.NET.Core.Native;
using Silk.NET.Vulkan;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Managers.Graphics.Upscaling;

/// <summary>
/// DLSS on one device through the engine's DLSS library: the instance and device extensions NGX needs before they are made, with
/// Ray Reconstruction's where it is asked for, then NGX on the device, whether Ray Reconstruction runs there, the size each mode
/// draws at, and DLSS features made and evaluated in command buffers.
/// </summary>
internal sealed unsafe class Dlss : IDisposable
{
    /// <summary>NGX's project id for the engine, a GUID as NGX asks of engines of their own.</summary>
    private const string ProjectId = "dc29c3ae-9728-46c0-b306-f3190660e8f9";

    /// <summary>Promoted to Vulkan 1.2, whose buffer device address the device turns on instead; Vulkan forbids both.</summary>
    private const string BufferDeviceAddressExtension = "VK_EXT_buffer_device_address";

    // The device extensions NGX named for DLSS, and for Ray Reconstruction, on each GPU model and driver, or why it named none; once
    // NGX has shut down on a device it answers NotImplemented, so a process asks once, about both.
    private static readonly Dictionary<GpuKey, NamedExtensions> NamedDeviceExtensions = new Dictionary<GpuKey, NamedExtensions>();

    private readonly LogCategory _log;
    private readonly bool _rayReconstruction;
    private readonly nint[] _strings;
    private readonly DlssApplication _application;
    private string? _noDenoising;
    private nint _context;
    private bool _disposed;

    private Dlss(LogCategory log, bool rayReconstruction)
    {
        _log = log;
        _rayReconstruction = rayReconstruction;
        Version? version = typeof(Dlss).Assembly.GetName().Version;
        string engineVersion = "0.0.0";
        if (version != null)
        {
            engineVersion = version.ToString(3);
        }

        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (localData.Length == 0)
        {
            localData = Path.GetTempPath();
        }

        DataPath = Path.Combine(localData, "Straylight", "Dlss");
        Directory.CreateDirectory(DataPath);
        _strings = new nint[4];
        _strings[0] = Marshal.StringToCoTaskMemUTF8(ProjectId);
        _strings[1] = Marshal.StringToCoTaskMemUTF8(engineVersion);
        _strings[2] = Marshal.StringToCoTaskMemUTF8(DataPath);
        _strings[3] = Marshal.StringToCoTaskMemUTF8(AppContext.BaseDirectory);
        _application = new DlssApplication();
        _application.ProjectId = (byte*)_strings[0];
        _application.EngineVersion = (byte*)_strings[1];
        _application.DataPath = (byte*)_strings[2];
        _application.RuntimePath = (byte*)_strings[3];
    }

    /// <summary>The instance extensions NGX needs.</summary>
    public string[] InstanceExtensions { get; private set; } = Array.Empty<string>();

    /// <summary>The folder NGX writes its log to.</summary>
    public string DataPath { get; }

    /// <summary>Whether Ray Reconstruction was asked for and runs on the started device.</summary>
    public bool HasRayReconstruction { get; private set; }

    /// <summary>
    /// DLSS where the engine's DLSS library is beside the program and NGX names the instance extensions it needs, with Ray
    /// Reconstruction's where asked to; otherwise logs why not and returns null.
    /// </summary>
    public static Dlss? TryLoad(Vk vk, LogCategory log, bool rayReconstruction)
    {
        if (!DlssNative.IsPresent())
        {
            log.Write(LogLevel.Information, "DLSS is off: the engine's DLSS library (" + DlssNative.Library + ") is not beside the program; Source/Native/Dlss builds it.");
            return null;
        }

        Dlss dlss = new Dlss(log, rayReconstruction);
        NamedExtensions upscaling = dlss.AskInstanceExtensions(false);
        if (upscaling.Names == null)
        {
            dlss.LogOff("NGX could not name the instance extensions it needs (NGX result 0x" + upscaling.Result.ToString("X8") + ")");
            dlss.Dispose();
            return null;
        }

        string[] names = upscaling.Names;
        for (int index = 0; index < names.Length; index++)
        {
            if (!vk.IsInstanceExtensionPresent(names[index]))
            {
                dlss.LogOff("NGX needs the instance extension " + names[index] + ", which Vulkan lacks");
                dlss.Dispose();
                return null;
            }
        }

        if (rayReconstruction)
        {
            NamedExtensions denoising = dlss.AskInstanceExtensions(true);
            names = dlss.AddDenoising(vk, names, denoising, default);
        }

        dlss.InstanceExtensions = names;
        return dlss;
    }

    /// <summary>
    /// The device extensions NGX needs on the physical device, with Ray Reconstruction's where asked to and it can run there, or
    /// null, having logged why, where DLSS doesn't run there.
    /// </summary>
    public string[]? GetDeviceExtensions(Vk vk, Instance instance, PhysicalDevice physicalDevice)
    {
        PhysicalDeviceProperties properties;
        vk.GetPhysicalDeviceProperties(physicalDevice, out properties);
        GpuKey upscalingKey = new GpuKey(properties.VendorID, properties.DeviceID, properties.DriverVersion, false);
        NamedExtensions upscaling = GetNamedDeviceExtensions(instance, physicalDevice, upscalingKey);
        if (upscaling.Names == null)
        {
            LogOff("the GPU or its driver has no DLSS (NGX result 0x" + upscaling.Result.ToString("X8") + ")");
            return null;
        }

        string[] names = upscaling.Names;
        for (int index = 0; index < names.Length; index++)
        {
            if (!vk.IsDeviceExtensionPresent(physicalDevice, names[index]))
            {
                LogOff("NGX needs the device extension " + names[index] + ", which the GPU lacks");
                return null;
            }
        }

        // Asked about even where it isn't wanted, for later devices in the process that want it.
        GpuKey denoisingKey = new GpuKey(properties.VendorID, properties.DeviceID, properties.DriverVersion, true);
        NamedExtensions denoising = GetNamedDeviceExtensions(instance, physicalDevice, denoisingKey);
        if (_rayReconstruction)
        {
            names = AddDenoising(vk, names, denoising, physicalDevice);
        }

        List<string> kept = new List<string>(names.Length);
        for (int index = 0; index < names.Length; index++)
        {
            if (names[index] != BufferDeviceAddressExtension)
            {
                kept.Add(names[index]);
            }
        }

        return kept.ToArray();
    }

    /// <summary>
    /// Starts NGX on the device and checks DLSS runs there, and Ray Reconstruction where asked to; otherwise logs why not and returns
    /// false, or leaves Ray Reconstruction off.
    /// </summary>
    public bool Start(Vk vk, Instance instance, PhysicalDevice physicalDevice, Device device)
    {
        nint getInstanceProcAddr = vk.Context.GetProcAddress("vkGetInstanceProcAddr");
        nint getDeviceProcAddr = vk.Context.GetProcAddress("vkGetDeviceProcAddr");
        DlssApplication application = _application;
        nint context = 0;
        uint result = DlssNative.FvDlssInit(&application, instance.Handle, physicalDevice.Handle, device.Handle, getInstanceProcAddr, getDeviceProcAddr, &context);
        if (DlssNative.Failed(result))
        {
            LogOff("NGX did not start DLSS on the GPU (NGX result 0x" + result.ToString("X8") + "); its log is in " + DataPath);
            return false;
        }

        _context = context;
        _log.Write(LogLevel.Information, "DLSS is on; NGX's log is in " + DataPath + ".");
        if (_rayReconstruction)
        {
            HasRayReconstruction = StartDenoising();
        }

        return true;
    }

    /// <summary>
    /// The size a mode draws the scene at for an output's, with Ray Reconstruction or plain DLSS. Returns the NGX result, as the
    /// calls below do: a frame asks, so a failure (<see cref="DlssNative.Failed"/>) is the caller's to take, not an exception.
    /// </summary>
    public uint GetRenderSize(UpscaleMode mode, bool denoise, int outputWidth, int outputHeight, out int renderWidth, out int renderHeight)
    {
        DlssMode dlssMode = ToDlss(mode);
        uint width = 0;
        uint height = 0;
        uint result = DlssNative.FvDlssRenderSize(_context, dlssMode, denoise, (uint)outputWidth, (uint)outputHeight, &width, &height);
        renderWidth = (int)width;
        renderHeight = (int)height;
        return result;
    }

    /// <summary>Records making a DLSS feature, or a Ray Reconstruction one, which must run before the feature evaluates.</summary>
    public uint CreateFeature(CommandBuffer commands, UpscaleMode mode, bool denoise, int renderWidth, int renderHeight, int outputWidth, int outputHeight, out nint feature)
    {
        DlssMode dlssMode = ToDlss(mode);
        nint made = 0;
        uint result = DlssNative.FvDlssCreate(_context, commands.Handle, dlssMode, denoise, (uint)renderWidth, (uint)renderHeight, (uint)outputWidth, (uint)outputHeight, &made);
        feature = made;
        return result;
    }

    /// <summary>Records upscaling a frame, which leaves NGX's own pipeline and descriptor sets bound.</summary>
    public uint Evaluate(CommandBuffer commands, nint feature, in DlssFrame frame)
    {
        DlssFrame copy = frame;
        return DlssNative.FvDlssEvaluate(_context, commands.Handle, feature, &copy);
    }

    /// <summary>What to say of a failed NGX result: what DLSS could not do, the result, and where NGX's log is when there is one.</summary>
    public static string Describe(uint result, string action, string? dataPath)
    {
        string text = "DLSS could not " + action + " (NGX result 0x" + result.ToString("X8") + ")";
        if (dataPath != null)
        {
            text = text + "; NGX's log is in " + dataPath;
        }

        return text + ".";
    }

    /// <summary>Releases a feature once the GPU has finished with it.</summary>
    public void ReleaseFeature(nint feature)
    {
        uint result = DlssNative.FvDlssRelease(feature);
        if (DlssNative.Failed(result))
        {
            _log.Write(LogLevel.Warning, "DLSS could not release a feature (NGX result 0x" + result.ToString("X8") + ").");
        }
    }

    /// <summary>Stops NGX on the device, after its features are released and before the device is destroyed.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_context != 0)
        {
            uint result = DlssNative.FvDlssShutdown(_context);
            _context = 0;
            if (DlssNative.Failed(result))
            {
                _log.Write(LogLevel.Warning, "NGX did not shut down (NGX result 0x" + result.ToString("X8") + ").");
            }
        }

        for (int index = 0; index < _strings.Length; index++)
        {
            Marshal.FreeCoTaskMem(_strings[index]);
        }
    }

    private NamedExtensions AskInstanceExtensions(bool denoise)
    {
        DlssApplication application = _application;
        uint count = 0;
        ExtensionProperties* extensions = null;
        uint result = DlssNative.FvDlssInstanceExtensions(&application, denoise, &count, &extensions);
        return Named(result, extensions, count);
    }

    private NamedExtensions GetNamedDeviceExtensions(Instance instance, PhysicalDevice physicalDevice, GpuKey key)
    {
        lock (NamedDeviceExtensions)
        {
            NamedExtensions? named;
            if (NamedDeviceExtensions.TryGetValue(key, out named))
            {
                return named;
            }

            DlssApplication application = _application;
            uint count = 0;
            ExtensionProperties* extensions = null;
            uint result = DlssNative.FvDlssDeviceExtensions(&application, key.Denoise, instance.Handle, physicalDevice.Handle, &count, &extensions);
            named = Named(result, extensions, count);
            NamedDeviceExtensions.Add(key, named);
            return named;
        }
    }

    private static NamedExtensions Named(uint result, ExtensionProperties* extensions, uint count)
    {
        NamedExtensions named = new NamedExtensions();
        named.Result = result;
        if (DlssNative.Failed(result))
        {
            return named;
        }

        string[] names = new string[count];
        for (int index = 0; index < count; index++)
        {
            byte* name = extensions[index].ExtensionName;
            string? text = SilkMarshal.PtrToString((nint)name);
            names[index] = text ?? string.Empty;
        }

        named.Names = names;
        return named;
    }

    /// <summary>
    /// The extensions with Ray Reconstruction's where NGX named them and they are present (on the physical device, or the instance
    /// when it is none); else notes why it can't run.
    /// </summary>
    private string[] AddDenoising(Vk vk, string[] names, NamedExtensions denoising, PhysicalDevice physicalDevice)
    {
        bool onDevice = physicalDevice.Handle != 0;
        string kind = "instance";
        if (onDevice)
        {
            kind = "device";
        }

        string[]? wanted = denoising.Names;
        if (wanted == null)
        {
            if (_noDenoising == null)
            {
                _noDenoising = "NGX could not name the " + kind + " extensions it needs (NGX result 0x" + denoising.Result.ToString("X8") + ")";
            }

            return names;
        }

        List<string> all = new List<string>(names);
        for (int index = 0; index < wanted.Length; index++)
        {
            string name = wanted[index];
            bool present = onDevice ? vk.IsDeviceExtensionPresent(physicalDevice, name) : vk.IsInstanceExtensionPresent(name);
            if (!present)
            {
                if (_noDenoising == null)
                {
                    _noDenoising = "it needs the " + kind + " extension " + name + ", which is missing";
                }

                return names;
            }

            if (!all.Contains(name))
            {
                all.Add(name);
            }
        }

        return all.ToArray();
    }

    /// <summary>Whether Ray Reconstruction runs on the started device; otherwise logs why not.</summary>
    private bool StartDenoising()
    {
        string? reason = _noDenoising;
        if (reason == null)
        {
            uint result = DlssNative.FvDlssCanDenoise(_context);
            if (!DlssNative.Failed(result))
            {
                _log.Write(LogLevel.Information, "DLSS Ray Reconstruction is on.");
                return true;
            }

            reason = "NGX has none on the GPU (NGX result 0x" + result.ToString("X8") + "); its runtime must be beside the program and NGX's log is in " + DataPath;
        }

        _log.Write(LogLevel.Information, "DLSS Ray Reconstruction is off: " + reason + ".");
        return false;
    }

    private static DlssMode ToDlss(UpscaleMode mode)
    {
        switch (mode)
        {
            case UpscaleMode.Quality:
                return DlssMode.Quality;
            case UpscaleMode.Dlaa:
                return DlssMode.Dlaa;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), "DLSS upscales in Quality or DLAA.");
        }
    }

    private void LogOff(string reason)
    {
        _log.Write(LogLevel.Information, "DLSS is off: " + reason + ".");
    }

    /// <summary>The extensions NGX named for a feature, or null and the NGX result saying why it named none.</summary>
    private sealed class NamedExtensions
    {
        public string[]? Names;
        public uint Result;
    }

    /// <summary>A GPU model and driver, and whether the extensions asked about are Ray Reconstruction's.</summary>
    private readonly struct GpuKey : IEquatable<GpuKey>
    {
        public readonly uint Vendor;
        public readonly uint Device;
        public readonly uint Driver;
        public readonly bool Denoise;

        public GpuKey(uint vendor, uint device, uint driver, bool denoise)
        {
            Vendor = vendor;
            Device = device;
            Driver = driver;
            Denoise = denoise;
        }

        public bool Equals(GpuKey other)
        {
            return Vendor == other.Vendor && Device == other.Device && Driver == other.Driver && Denoise == other.Denoise;
        }

        public override bool Equals(object? obj)
        {
            if (obj is GpuKey)
            {
                GpuKey other = (GpuKey)obj;
                return Equals(other);
            }

            return false;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Vendor, Device, Driver, Denoise);
        }
    }
}
