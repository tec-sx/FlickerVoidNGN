namespace Straylight.Extensions.Foliage.Plants;

/// <summary>What one order of branches grows like: the trunk, the limbs off it, their boughs and the boughs' twigs. Shares are of the parent's.</summary>
internal struct BranchLevel
{
    /// <summary>How many grow on each parent.</summary>
    public int Count;

    /// <summary>Degrees between it and its parent.</summary>
    public float Angle;

    public float Length;
    public float Radius;

    /// <summary>The share along the parent below which none grow.</summary>
    public float Start;

    /// <summary>Radians its way wanders a section.</summary>
    public float Gnarl;

    /// <summary>The share of its radius lost by its end.</summary>
    public float Taper;

    /// <summary>Rings along it, and corners round it.</summary>
    public int Sections;
    public int Sides;
}
