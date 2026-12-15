using System;
using System.IO;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>Reads <c>.slmat</c> files for the Resource Manager straight into the material table, packed with their parents and master.</summary>
internal sealed class MaterialLoader : IResourceLoader<Material>
{
    private readonly MaterialTable _table;

    public MaterialLoader(MaterialTable table)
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

    public Material Load(Stream file, string path)
    {
        return _table.LoadFile(file, path);
    }

    public void Save(Material resource, Stream file)
    {
        throw new NotSupportedException("Material files are written by the editor.");
    }
}
