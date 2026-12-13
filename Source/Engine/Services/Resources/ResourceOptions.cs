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
}
