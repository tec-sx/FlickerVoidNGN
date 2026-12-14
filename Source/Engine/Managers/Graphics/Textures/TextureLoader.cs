using System;
using System.IO;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Textures;

/// <summary>Reads <c>.dds</c> files for the Resource Manager straight into the texture table, so a texture is on the GPU once it is loaded.</summary>
internal sealed class TextureLoader : IResourceLoader<Texture>
{
    private readonly TextureTable _table;

    public TextureLoader(TextureTable table)
    {
        _table = table;
    }

    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public Texture Load(Stream file, string path)
    {
        return _table.LoadFile(file, path);
    }

    public void Save(Texture resource, Stream file)
    {
        throw new NotSupportedException("Textures are written by the content build.");
    }
}
