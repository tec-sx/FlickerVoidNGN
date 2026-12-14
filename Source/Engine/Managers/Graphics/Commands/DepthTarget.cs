using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Commands;

/// <summary>The depth texture a render pass tests against, and how it starts.</summary>
public struct DepthTarget
{
    public GpuTexture Texture;
    public LoadAction Load;
    public float ClearDepth;

    public DepthTarget(GpuTexture texture, LoadAction load = LoadAction.Load, float clearDepth = 1)
    {
        Texture = texture;
        Load = load;
        ClearDepth = clearDepth;
    }
}
