using System;
using System.IO;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Flow;

/// <summary>Reads <c>.slflow</c> files for the Resource Manager, each node through the kind its type names.</summary>
internal sealed class FlowGraphLoader : IResourceLoader<FlowGraph>
{
    private readonly FlowNodeTypes _types;

    public FlowGraphLoader(FlowNodeTypes types)
    {
        _types = types;
    }

    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public FlowGraph Load(Stream file, string path)
    {
        MemoryStream copy = new MemoryStream();
        file.CopyTo(copy);
        ReadOnlySpan<byte> text = copy.GetBuffer().AsSpan(0, (int)copy.Length);
        if (text.Length >= 3 && text[0] == 0xEF && text[1] == 0xBB && text[2] == 0xBF)
        {
            text = text.Slice(3);
        }

        return FlowGraph.Read(text, path, _types);
    }

    public void Save(FlowGraph resource, Stream file)
    {
        throw new NotSupportedException("Flow graphs are written by the editor.");
    }
}
