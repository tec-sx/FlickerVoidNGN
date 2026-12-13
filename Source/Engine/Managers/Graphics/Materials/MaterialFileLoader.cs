using System;
using System.IO;
using System.Text.Json;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>Loads <c>.fvmat</c> files for the Resource Manager.</summary>
internal sealed class MaterialFileLoader : IResourceLoader<MaterialFile>
{
    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public MaterialFile Load(Stream file, string path)
    {
        JsonDocument document = MaterialJson.Parse(file, path);
        try
        {
            return MaterialJson.ReadMaterial(document.RootElement, path);
        }
        finally
        {
            document.Dispose();
        }
    }

    public void Save(MaterialFile resource, Stream file)
    {
        throw new NotSupportedException("Material files are written by the editor.");
    }
}
