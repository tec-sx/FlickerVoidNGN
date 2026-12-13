using System;
using System.IO;

using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Tests.Pipelines;

public sealed class ShaderLibraryTestsBuilder : IDisposable
{
    private readonly MemoryFileSource _files = new MemoryFileSource("Test files");
    private Log? _log;
    private MemoryManager? _memory;
    private ResourceManager? _resources;

    public MemoryFileSource Files => _files;

    /// <summary>The engine's content as the content build made it beside the tests, after the test's own files.</summary>
    public ShaderLibrary Build(string folder = ShaderLibrary.EngineFolder)
    {
        LogOptions logOptions = new LogOptions();
        _log = new Log(logOptions);
        _memory = new MemoryManager(new MemoryOptions(), _log.Category("Memory"));
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        ResourceOptions resourceOptions = new ResourceOptions();
        resourceOptions.Sources = new IFileSource[] { _files, new FolderSource(content) };
        _resources = new ResourceManager(resourceOptions, _log.Category("Resources"), _memory);
        return new ShaderLibrary(_resources, folder);
    }

    public void Dispose()
    {
        _resources?.Dispose();
        _memory?.Dispose();
        _log?.Dispose();
    }
}
