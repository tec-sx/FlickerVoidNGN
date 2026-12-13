using System.IO;
using System.Text.Json.Serialization.Metadata;

namespace Straylight.Engine.Services.Resources;

/// <summary>Reads and writes one kind of JSON file through its generated information.</summary>
internal sealed class JsonLoader<T> : IResourceLoader<T>
    where T : class
{
    private readonly JsonTypeInfo<T> _typeInfo;

    public JsonLoader(JsonTypeInfo<T> typeInfo)
    {
        _typeInfo = typeInfo;
    }

    public bool CanSave => true;

    public T Load(Stream file, string path)
    {
        return JsonFiles.Read(file, _typeInfo, path);
    }

    public void Save(T resource, Stream file)
    {
        JsonFiles.Write(file, resource, _typeInfo);
    }
}
