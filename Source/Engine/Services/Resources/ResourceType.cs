using System.Text.Json.Serialization.Metadata;

namespace Straylight.Engine.Services.Resources;

/// <summary>A kind of file as its owner declares it to the Resource Manager: a name, its extensions and how to read it.</summary>
public sealed class ResourceType<T>
    where T : class
{
    public readonly string Name;
    public readonly string[] Extensions;
    public readonly IResourceLoader<T> Loader;

    internal ResourceType(string name, string[] extensions, IResourceLoader<T> loader)
    {
        Name = name;
        Extensions = extensions;
        Loader = loader;
    }
}

/// <summary>Makes kinds of files.</summary>
public static class ResourceType
{
    /// <summary>A text file read and written through its source-generated JSON information, with comments and trailing commas allowed.</summary>
    public static ResourceType<T> Json<T>(JsonTypeInfo<T> typeInfo, string[] extensions)
        where T : class
    {
        JsonLoader<T> loader = new JsonLoader<T>(typeInfo);
        return new ResourceType<T>(typeof(T).Name, extensions, loader);
    }

    public static ResourceType<T> Binary<T>(string name, IResourceLoader<T> loader, string[] extensions)
        where T : class
    {
        return new ResourceType<T>(name, extensions, loader);
    }
}
