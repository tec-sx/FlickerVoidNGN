using System;

namespace Straylight.Engine.Graphics.Materials;

/// <summary>What the passes must know of a material before they draw it.</summary>
[Flags]
public enum MaterialFlags : byte
{
    None = 0,

    /// <summary>It cuts holes where its paint is thin (its cutoff is above 0), which shadows and rays must know.</summary>
    Cutout = 1,

    /// <summary>Glass: the transparent pass draws it over the lit scene instead of the geometry pass, and shadows and rays pass through it.</summary>
    Transparent = 2,

    /// <summary>Its master draws both sides of its surfaces.</summary>
    TwoSided = 4,

    /// <summary>The view goes down into its painting's relief (its parallax is above 0).</summary>
    Deep = 8,
}
