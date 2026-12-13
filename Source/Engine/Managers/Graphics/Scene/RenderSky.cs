using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>The painted sky a scene shows: its mask image and which way north lies in the world, in degrees.</summary>
public struct RenderSky
{
    public TextureHandle Mask;
    public float North;

    public RenderSky(TextureHandle mask, float north)
    {
        Mask = mask;
        North = north;
    }
}
