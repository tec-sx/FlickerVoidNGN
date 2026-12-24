using System;

namespace Straylight.Engine.Services.Resources;

/// <summary>Where files come from; a later source wins over an earlier one.</summary>
public sealed class ResourceOptions
{
    public IFileSource[] Sources;

    public ResourceOptions()
    {
        Sources = Array.Empty<IFileSource>();
    }

    /// <summary>Lays one more source over those there.</summary>
    public void Add(IFileSource source)
    {
        IFileSource[] sources = new IFileSource[Sources.Length + 1];
        Sources.CopyTo(sources, 0);
        sources[Sources.Length] = source;
        Sources = sources;
    }
}
