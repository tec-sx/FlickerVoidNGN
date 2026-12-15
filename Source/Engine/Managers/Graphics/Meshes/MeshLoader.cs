using System;
using System.IO;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Meshes;

/// <summary>Reads <c>.slmodel</c> files for the Resource Manager straight into the mesh table, so a mesh is on the GPU once it is loaded.</summary>
internal sealed class MeshLoader : IResourceLoader<Mesh>
{
    private readonly MeshTable _table;

    public MeshLoader(MeshTable table)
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

    public Mesh Load(Stream file, string path)
    {
        return _table.LoadFile(file, path);
    }

    public void Save(Mesh resource, Stream file)
    {
        throw new NotSupportedException("Model files are written by the content build.");
    }
}
