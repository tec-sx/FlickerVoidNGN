using System.IO;

using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>Reads and writes <c>.fvprobes</c> files for the Resource Manager: a baked grid of probes, which a render scene's probe volume takes.</summary>
internal sealed class IrradianceProbesLoader : IResourceLoader<IrradianceProbes>
{
    private readonly ResourceManager _resources;
    private readonly MemoryManager _memory;

    public IrradianceProbesLoader(ResourceManager resources, MemoryManager memory)
    {
        _resources = resources;
        _memory = memory;
    }

    public bool CanSave
    {
        get
        {
            return true;
        }
    }

    public IrradianceProbes Load(Stream file, string path)
    {
        NativeBuffer<byte> bytes = _resources.ReadNative(file, path, MemoryTagType.Resources);
        try
        {
            return IrradianceProbes.Load(bytes.AsSpan());
        }
        finally
        {
            _memory.Free(ref bytes);
        }
    }

    public void Save(IrradianceProbes resource, Stream file)
    {
        resource.Save(file);
    }
}
