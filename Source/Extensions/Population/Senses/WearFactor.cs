using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses;

/// <summary>What a tag on a person, for something worn or carried, does to how it shows and sounds.</summary>
public struct WearFactor
{
    public Tag Tag;

    /// <summary>Times how well it is seen.</summary>
    public float Sight;

    /// <summary>Times how loud its steps are.</summary>
    public float Noise;

    /// <summary>The metres within which others see who it is, as under a hood; <see cref="float.MaxValue"/> when it hides nothing.</summary>
    public float KnownWithin;
}
