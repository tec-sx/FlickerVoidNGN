using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Services.Tests.Memory;

/// <summary>Builds the memory manager under test with a small play budget.</summary>
internal sealed class MemoryManagerTestsBuilder
{
    private long _playBudgetBytes = 64L * 1024 * 1024;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 4096);

    public MemoryManagerTestsBuilder WithPlayBudget(long bytes)
    {
        _playBudgetBytes = bytes;
        return this;
    }

    public MemoryManager Build()
    {
        LogOptions logOptions = new LogOptions();
        logOptions.Outputs = new ILogOutput[] { Output };
        Log log = new Log(logOptions);
        MemoryOptions options = new MemoryOptions();
        options.PlayBudgetBytes = _playBudgetBytes;
        return new MemoryManager(options, log.Category("Memory"));
    }
}
