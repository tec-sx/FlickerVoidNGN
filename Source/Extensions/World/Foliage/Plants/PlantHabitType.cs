namespace Straylight.Extensions.Foliage.Plants;

/// <summary>The kinds of plant there are ready numbers for.</summary>
public enum PlantHabitType : byte
{
    /// <summary>A broad tree with a round crown: oak, lime.</summary>
    Round,

    /// <summary>A narrow column: poplar, cypress.</summary>
    Columnar,

    /// <summary>A cone of tiers: spruce, fir.</summary>
    Conifer,

    /// <summary>A light tree on a thin trunk: birch.</summary>
    Slender,

    /// <summary>Boughs that hang to the ground: willow.</summary>
    Weeping,

    /// <summary>A clipped tree on a clear trunk, along a street.</summary>
    City,

    /// <summary>Bare wood.</summary>
    Dead,
    Bush,
    Grass,
    Reed,
    Flower,

    /// <summary>Flat against a wall.</summary>
    Ivy,
}
