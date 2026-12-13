using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Logging;

/// <summary>Builds the log under test, writing into a memory output the test reads back.</summary>
internal sealed class LogTestsBuilder
{
    private LogLevel _level = LogLevel.Information;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 1024);

    public LogTestsBuilder WithLevel(LogLevel level)
    {
        _level = level;
        return this;
    }

    public Log Build()
    {
        LogOptions options = new LogOptions();
        options.Level = _level;
        options.Outputs = new ILogOutput[] { Output };
        return new Log(options);
    }
}
