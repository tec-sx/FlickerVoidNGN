using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Tests;

/// <summary>The Engine's services the root's parts are made with, over files held in memory.</summary>
public sealed class TestResources : IDisposable
{
    private readonly MemoryManager _memory;

    public TestResources()
    {
        LogOptions logOptions = new LogOptions();
        logOptions.Outputs = new ILogOutput[] { Output };
        Log = new Log(logOptions);
        MemoryOptions memoryOptions = new MemoryOptions();
        memoryOptions.FrameArenaBytes = 4096;
        _memory = new MemoryManager(memoryOptions, Log.Category("Memory"));
        ResourceOptions options = new ResourceOptions();
        options.Sources = new IFileSource[] { Files };
        Resources = new ResourceManager(options, Log.Category("Resources"), _memory);
        Configuration = new ConfigurationManager(Log.Category("Configuration"));
    }

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 4096);

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public Log Log { get; }

    public ResourceManager Resources { get; }

    public ConfigurationManager Configuration { get; }

    public void Dispose()
    {
        Resources.Dispose();
        _memory.Dispose();
    }
}
