using FlickerVoid.EngineLegacy.Graphics.Resources;

namespace FlickerVoid.EngineLegacy.Graphics.Textures;

/// <summary>A 2D GPU texture.</summary>
public interface ITexture : IGraphicsResource
{
    TextureDescription Description { get; }
}

