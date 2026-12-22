namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>The curve that brings the graded scene's unbounded light into the screen's range; a new one is a value here and a case in Post.hlsl's Tonemap.</summary>
public enum Tonemapper : uint
{
    /// <summary>Leaves the light as it is, clipping what is brighter than white.</summary>
    None,

    /// <summary>John Hable's filmic curve from Uncharted 2: a soft toe and a long shoulder that turns bright colours pastel.</summary>
    Uncharted2,

    /// <summary>Krzysztof Narkowicz's fit of the ACES film curve: more contrast and saturation than Uncharted 2.</summary>
    Aces,
}
