using System;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>One written message on its way to the outputs; an output that keeps it copies the text.</summary>
public readonly ref struct LogEntry
{
    public readonly DateTime Time;
    public readonly string Category;
    public readonly LogLevel Level;
    public readonly ReadOnlySpan<char> Message;
    public readonly Exception? Exception;

    public LogEntry(DateTime time, string category, LogLevel level, ReadOnlySpan<char> message, Exception? exception)
    {
        Time = time;
        Category = category;
        Level = level;
        Message = message;
        Exception = exception;
    }
}
