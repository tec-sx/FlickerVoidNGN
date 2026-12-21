using System;
using System.IO;

using Microsoft.Extensions.Logging;
using Silk.NET.Vulkan;

using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;

namespace Straylight.Engine.Managers.Graphics.Tests.Pipelines;

/// <summary>Builds devices that keep their pipeline cache in a folder of the test's own, and makes pipelines for the driver to compile.</summary>
internal sealed class GpuPipelineCacheTestsBuilder : IDisposable
{
    private readonly GraphicsDeviceTestsBuilder _devices = new GraphicsDeviceTestsBuilder();
    private readonly string _root;

    public GpuPipelineCacheTestsBuilder()
    {
        string name = "straylight-pipelines-" + Guid.NewGuid().ToString("N");
        _root = Path.Combine(Path.GetTempPath(), name);
        Folder = Path.Combine(_root, "Cache");
    }

    public string Folder { get; }

    public GraphicsDevice Build()
    {
        return _devices.WithPipelineCache(Folder).Build();
    }

    public GraphicsDevice BuildWithoutFolder()
    {
        GraphicsDeviceTestsBuilder devices = _devices.WithPipelineCache(null);
        return devices.Build();
    }

    /// <summary>A device whose cache folder cannot be made, as a file has its name.</summary>
    public GraphicsDevice BuildWithAFileInTheFoldersPlace()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Folder, "in the way");
        return Build();
    }

    /// <summary>Where a device of this machine keeps its file in the folder.</summary>
    public string GetFilePath()
    {
        GraphicsDevice device = BuildWithoutFolder();
        string name = GetName(device);
        device.Dispose();
        return Path.Combine(Folder, name);
    }

    public bool IsThisDriversCache(string path)
    {
        GraphicsDevice device = BuildWithoutFolder();
        device.Vk.GetPhysicalDeviceProperties(device.PhysicalDevice, out PhysicalDeviceProperties properties);
        byte[] id = GetId(properties);
        byte[] bytes = File.ReadAllBytes(path);
        device.Dispose();
        return PipelineCacheFile.IsFor(bytes, properties.VendorID, properties.DeviceID, id);
    }

    public void MakeSolidPipeline(GraphicsDevice device)
    {
        GpuPipeline pipeline = _devices.CreatePipeline(device, TestShaders.FullScreenVertex, TestShaders.SolidColorPixel);
        pipeline.Dispose();
    }

    public void MakeTexturedPipeline(GraphicsDevice device)
    {
        GpuPipeline pipeline = _devices.CreatePipeline(device, TestShaders.FullScreenVertex, TestShaders.TexturedPixel);
        pipeline.Dispose();
    }

    public int CountLogged(LogLevel level, string text)
    {
        return _devices.CountLogged(level, text);
    }

    public void Dispose()
    {
        _devices.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    private static string GetName(GraphicsDevice device)
    {
        device.Vk.GetPhysicalDeviceProperties(device.PhysicalDevice, out PhysicalDeviceProperties properties);
        byte[] id = GetId(properties);
        return PipelineCacheFile.GetName(properties.VendorID, properties.DeviceID, id);
    }

    private static unsafe byte[] GetId(PhysicalDeviceProperties properties)
    {
        byte[] id = new byte[PipelineCacheFile.IdSize];
        for (int index = 0; index < id.Length; index++)
        {
            id[index] = properties.PipelineCacheUuid[index];
        }

        return id;
    }
}
