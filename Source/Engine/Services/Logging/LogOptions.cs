using System;

using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Services.Logging;

/// <summary>How the log starts: the level of categories that set none, and where messages go.</summary>
public sealed class LogOptions
{
    public LogLevel Level;
    public ILogOutput[] Outputs;

    public LogOptions()
    {
        Level = LogLevel.Information;
        Outputs = Array.Empty<ILogOutput>();
    }
}
