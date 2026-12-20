using System;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>How the log starts: the level of categories that set none, and where messages go.</summary>
public sealed class LogOptions
{
    public LogLevel Level;
    public ILogOutput[] Outputs;

    /// <summary>
    /// Whether an exception nothing caught is written, at Critical, and flushed before the program ends. Off for a log made by
    /// itself; <c>EngineOptions</c> turns it on, so every program on the engine leaves the reason it ended.
    /// </summary>
    public bool RecordCrashes;

    public LogOptions()
    {
        Level = LogLevel.Information;
        Outputs = Array.Empty<ILogOutput>();
    }
}
