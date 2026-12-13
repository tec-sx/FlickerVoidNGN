using System;
using System.IO;
using System.Text.Json;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>Loads <c>.fvmaster</c> files for the Resource Manager.</summary>
internal sealed class MasterFileLoader : IResourceLoader<MasterFile>
{
    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public MasterFile Load(Stream file, string path)
    {
        JsonDocument document = MaterialJson.Parse(file, path);
        try
        {
            return MaterialJson.ReadMaster(document.RootElement, path);
        }
        finally
        {
            document.Dispose();
        }
    }

    public void Save(MasterFile resource, Stream file)
    {
        throw new NotSupportedException("Master files are written by hand.");
    }
}
