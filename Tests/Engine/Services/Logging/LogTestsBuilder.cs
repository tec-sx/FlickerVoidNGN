using Microsoft.Extensions.Logging;

using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Services.Tests.Logging;

/// <summary>Builds the log under test, writing into a memory output the test reads back.</summary>
internal sealed class LogTestsBuilder
{
    private readonly List<ILogOutput> _outputs = new List<ILogOutput>();
    private LogLevel _level = LogLevel.Information;
    private bool _behind;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 1024);

    public LogTestsBuilder WithLevel(LogLevel level)
    {
        _level = level;
        return this;
    }

    /// <summary>A log whose lines below a warning are written by its own thread.</summary>
    public LogTestsBuilder WritingBehind()
    {
        _behind = true;
        return this;
    }

    public LogTestsBuilder WithOutput(ILogOutput output)
    {
        _outputs.Add(output);
        return this;
    }

    public Log Build()
    {
        LogOptions options = new LogOptions();
        options.Level = _level;
        options.WriteBehind = _behind;
        _outputs.Insert(0, Output);
        options.Outputs = _outputs.ToArray();
        return new Log(options);
    }
}
