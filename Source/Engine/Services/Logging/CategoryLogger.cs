using System;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>A .NET logger over one category, for libraries; its messages are put together by the library's own formatter.</summary>
internal sealed class CategoryLogger : ILogger
{
    private readonly LogCategory _category;

    public CategoryLogger(LogCategory category)
    {
        _category = category;
    }

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel != LogLevel.None && _category.IsOn(logLevel);
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }

        string message = formatter(state, exception);
        if (exception is null)
        {
            _category.Write(logLevel, message);
        }
        else
        {
            _category.Write(logLevel, message, exception);
        }
    }
}
