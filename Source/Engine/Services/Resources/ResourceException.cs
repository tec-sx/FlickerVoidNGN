using System;

namespace Straylight.Engine.Services.Resources;

/// <summary>A file that is missing, broken or of the wrong kind, with its path.</summary>
public sealed class ResourceException : Exception
{
    public readonly string Path;

    public ResourceException(string path, string message, Exception? inner)
        : base(message, inner)
    {
        Path = path;
    }
}
