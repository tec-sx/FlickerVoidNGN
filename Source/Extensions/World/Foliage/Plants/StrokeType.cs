namespace Straylight.Extensions.Foliage.Plants;

/// <summary>The brush stroke a clump or a tuft is painted with.</summary>
public enum StrokeType : byte
{
    Broad,
    Pointed,
    Needle,
    Frond,
    Petal,

    /// <summary>Grass, from the foot of its card.</summary>
    Blade,

    /// <summary>Stiff leaves and seed heads, from the foot of their card.</summary>
    Reed,
}
