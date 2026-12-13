using System.Numerics;

using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Commands;

/// <summary>A texture a render pass draws to, and how it starts.</summary>
public struct ColorTarget
{
    public GpuTexture Texture;
    public LoadAction Load;
    public Vector4 ClearColor;

    public ColorTarget(GpuTexture texture, LoadAction load = LoadAction.Load, Vector4 clearColor = default)
    {
        Texture = texture;
        Load = load;
        ClearColor = clearColor;
    }
}
