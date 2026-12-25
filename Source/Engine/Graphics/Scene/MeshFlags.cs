using System;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>How a mesh is drawn beyond its looks.</summary>
[Flags]
public enum MeshFlags : byte
{
    None = 0,

    /// <summary>Drawn into shadows alone.</summary>
    ShadowOnly = 1,

    /// <summary>Drawn only as its outline, never seen or casting shadows, such as a doorway.</summary>
    OutlineOnly = 2,

    /// <summary>Kept where the cutaway would cut it.</summary>
    Uncut = 4,

    /// <summary>Drawn black and white.</summary>
    Greyed = 8,

    /// <summary>Its uv counts metres along its surface and runs on over its parts, so what is painted on it lies by them.</summary>
    MetricUv = 16,

    /// <summary>
    /// Skinned as it is drawn, its skinned parts in one instanced draw with every other mesh's of the same part, material, outline
    /// and flags: for crowds, whose many poses would each take a skinning dispatch and buffers of their own.
    /// </summary>
    InstancedSkin = 32,
}
