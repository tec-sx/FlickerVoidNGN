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

    /// <summary>
    /// Whether messages below a warning are taken into a ring and handed to the outputs by a thread of the log's own, so a line
    /// logged inside a frame costs that frame a copy and no system call. A warning or worse is still written and flushed before
    /// the call returns, after all that waited. Off unless a program turns it on, as tests read their output at once.
    /// </summary>
    public bool WriteBehind;

    public LogOptions()
    {
        Level = LogLevel.Information;
        Outputs = Array.Empty<ILogOutput>();
    }
}
