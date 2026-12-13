using System.IO;

namespace Straylight.Engine.Services.Resources;

/// <summary>Turns a whole file into an object, and back when the kind can be written; each owner of a kind of file has its own.</summary>
public interface IResourceLoader<T>
    where T : class
{
    bool CanSave { get; }

    T Load(Stream file, string path);

    void Save(T resource, Stream file);
}
