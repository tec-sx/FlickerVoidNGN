using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Matter;

/// <summary>What a thing is made of: how heavy, how slippery, how it sounds, breaks and burns.</summary>
public sealed class PropMatter
{
    public string Name = string.Empty;

    /// <summary>Kilograms a cubic metre of the stuff; under 1,000 it floats.</summary>
    public float Density = 600;

    /// <summary>A part is a shell of so many metres; 0 for full stuff.</summary>
    public float Thickness;
    public float Friction = 0.5f;
    public float Bounce = 0.05f;

    /// <summary>It breaks when it meets something that does not give so fast, in metres a second; 0 never.</summary>
    public float BreakSpeed;

    /// <summary>What a knock sounds like, and from how fast the hard one is heard.</summary>
    public string Soft = string.Empty;
    public string Hard = string.Empty;
    public float HardSpeed = 3;

    /// <summary>A loop while it is dragged, and the sound of its breaking.</summary>
    public string Scrape = string.Empty;
    public string Break = string.Empty;

    /// <summary>How far people hear it, times how loud it was.</summary>
    public float Loudness = 1;

    /// <summary>How long one kilogram burns; 0 does not.</summary>
    public float BurnSeconds;

    /// <summary>What its breaking leaves on the ground: a material; empty for nothing.</summary>
    public string Mark = string.Empty;

    /// <summary>The tag its props carry, such as <c>Surface.Wood</c>.</summary>
    public Tag Surface;
}
