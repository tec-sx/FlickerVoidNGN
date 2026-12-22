using System.Numerics;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Framework.Presentation.Graphics.Volumes;

/// <summary>An irradiance volume: an unturned box around its entity filled with a grid of probes, and the probes baked for it, if any.</summary>
public struct ProbeDescription
{
    /// <summary>Width, height and length of the box, centred on the entity.</summary>
    public Vector3 Size;

    public int CountX;
    public int CountY;
    public int CountZ;

    /// <summary>The probes baked with the same counts, or null to light by live rays or the ambient light alone.</summary>
    public IrradianceProbes? Baked;

    /// <summary>The file they were read from; empty for others.</summary>
    public string BakedPath;

    public ProbeDescription(Vector3 size, int countX, int countY, int countZ)
    {
        Size = size;
        CountX = countX;
        CountY = countY;
        CountZ = countZ;
        Baked = null;
        BakedPath = string.Empty;
    }
}
