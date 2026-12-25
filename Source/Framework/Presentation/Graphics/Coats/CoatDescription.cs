using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Framework.Graphics.Coats;

/// <summary>What is painted on an entity and on what hangs under it: how much of each layer lies where, and what the layers are of.</summary>
public struct CoatDescription
{
    /// <summary>The paint, null for a thing nothing was painted on yet.</summary>
    public Coat? Coat;

    /// <summary>The file the paint was read from, whose changes it follows; empty for paint made in code.</summary>
    public string File;

    /// <summary>The layers' materials, that of layer 1 first, a later one over an earlier; a layer of none is not drawn.</summary>
    public Material?[] Layers;

    public CoatDescription(Coat? coat, string file, Material?[] layers)
    {
        Coat = coat;
        File = file;
        Layers = layers;
    }
}
