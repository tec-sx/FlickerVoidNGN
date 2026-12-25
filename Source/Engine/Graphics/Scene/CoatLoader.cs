using System.IO;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>Reads and writes <c>.slcoat</c> files for the Resource Manager: the paint of one thing, which a render scene's coat takes.</summary>
internal sealed class CoatLoader : IResourceLoader<Coat>
{
    public bool CanSave
    {
        get { return true; }
    }

    public Coat Load(Stream file, string path)
    {
        return Coat.Read(file);
    }

    public void Save(Coat resource, Stream file)
    {
        resource.Save(file);
    }
}
