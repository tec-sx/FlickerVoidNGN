using System;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>Lets code that wants a logger factory write into the log; each logger it makes wraps the category of its name.</summary>
internal sealed class LogFactory : ILoggerFactory
{
    private readonly Log _log;

    public LogFactory(Log log)
    {
        _log = log;
    }

    public ILogger CreateLogger(string categoryName)
    {
        LogCategory category = _log.Category(categoryName);
        return new CategoryLogger(category);
    }

    public void AddProvider(ILoggerProvider provider)
    {
        throw new NotSupportedException("The engine's log takes outputs (Log.AddOutput), not logger providers.");
    }

    public void Dispose()
    {
    }
}
