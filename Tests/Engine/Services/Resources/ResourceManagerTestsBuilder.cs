using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Tests.Resources;

/// <summary>Builds the resource manager under test over the sources a test gives, with the Mood and Shout kinds registered.</summary>
internal sealed class ResourceManagerTestsBuilder : IDisposable
{
    private readonly List<IFileSource> _sources = new List<IFileSource>();
    private MemoryManager? _memory;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 4096);

    public ShoutLoader Shouts { get; } = new ShoutLoader();

    public MemoryManager Memory => _memory!;

    public ResourceManagerTestsBuilder WithSource(IFileSource source)
    {
        _sources.Add(source);
        return this;
    }

    public ResourceManager Build()
    {
        LogOptions logOptions = new LogOptions();
        logOptions.Outputs = new ILogOutput[] { Output };
        Log log = new Log(logOptions);
        MemoryOptions memoryOptions = new MemoryOptions();
        memoryOptions.FrameArenaBytes = 4096;
        _memory = new MemoryManager(memoryOptions, log.Category("Memory"));
        ResourceOptions options = new ResourceOptions();
        options.Sources = _sources.ToArray();
        ResourceManager resources = new ResourceManager(options, log.Category("Resources"), _memory);
        ResourceType<Mood> moods = ResourceType.Json(TestJsonContext.Default.Mood, new string[] { ".fvmood" });
        ResourceType<Shout> shouts = ResourceType.Binary("shout", Shouts, new string[] { ".shout" });
        resources.Register(moods);
        resources.Register(shouts);
        return resources;
    }

    public void Dispose()
    {
        _memory?.Dispose();
    }
}
