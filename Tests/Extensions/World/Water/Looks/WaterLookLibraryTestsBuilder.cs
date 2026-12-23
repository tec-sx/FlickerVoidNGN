using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Water.Looks;

namespace Straylight.Extensions.Water.Tests.Looks;

/// <summary>Builds a <see cref="WaterLookLibrary"/> over files held in memory, or over the extension's own looks as built.</summary>
public sealed class WaterLookLibraryTestsBuilder : IDisposable
{
    private readonly MemoryLogOutput _output = new MemoryLogOutput(16, 4096);
    private readonly MemoryManager _memory;
    private readonly WaterLookLibrary _library;

    public WaterLookLibraryTestsBuilder()
        : this(new MemoryFileSource("content"))
    {
    }

    private WaterLookLibraryTestsBuilder(IFileSource files)
    {
        LogOptions logOptions = new LogOptions();
        logOptions.Outputs = new ILogOutput[] { _output };
        Log log = new Log(logOptions);
        _memory = new MemoryManager(new MemoryOptions(), log.Category("Memory"));
        ResourceOptions options = new ResourceOptions();
        options.Sources = new IFileSource[] { files };
        Resources = new ResourceManager(options, log.Category("Resources"), _memory);
        _library = new WaterLookLibrary(Resources, log.Category("Water"));
        Files = files as MemoryFileSource;
    }

    /// <summary>The files in memory; none over the looks as built.</summary>
    public MemoryFileSource? Files { get; }

    public ResourceManager Resources { get; }

    /// <summary>What was told, a line each.</summary>
    public List<string> Told
    {
        get
        {
            List<string> lines = new List<string>();
            for (int i = 0; i < _output.Count; i++)
            {
                lines.Add(_output.GetText(i).ToString());
            }

            return lines;
        }
    }

    /// <summary>Over the looks the extension ships, <c>Looks/CalmLake.slwater</c> and the others.</summary>
    public static WaterLookLibraryTestsBuilder OverTheLooksAsBuilt()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "Content", "Extensions", "Water");
        return new WaterLookLibraryTestsBuilder(new FolderSource(folder));
    }

    public WaterLookLibrary Build()
    {
        return _library;
    }

    public void Dispose()
    {
        _library.Dispose();
        Resources.Dispose();
        _memory.Dispose();
    }
}
