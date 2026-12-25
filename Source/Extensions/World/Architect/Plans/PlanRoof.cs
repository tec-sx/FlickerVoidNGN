using System.Collections.Generic;

namespace Straylight.Extensions.Architect.Plans;

/// <summary>
/// A roof over a storey or one of its rooms: its form, the pitch in degrees, how far it reaches beyond the walls and how thick it
/// is; the walls whose ends stand upright in gables, the wall a shed's low edge is over, a flat roof's rim, and a look of its own.
/// </summary>
public sealed class PlanRoof
{
    public const float DefaultPitch = 35;
    public const float DefaultOverhang = 0.3f;
    public const float DefaultThickness = 0.2f;
    public const float DefaultParapet = 0.4f;

    public int Id;
    public int Storey;
    public RoofKindType Kind = RoofKindType.Hip;

    /// <summary>The room it covers; empty for the whole storey.</summary>
    public string Over = string.Empty;

    public float Pitch = DefaultPitch;
    public float Overhang = DefaultOverhang;
    public float Thickness = DefaultThickness;
    public readonly List<int> Gables = new List<int>();

    /// <summary>The wall under a shed's low edge; 0 for the longest.</summary>
    public int Eave;

    public float Parapet = DefaultParapet;

    /// <summary>The material it is drawn with; empty for the building's.</summary>
    public string Material = string.Empty;

    public PlanRoof(int id, int storey)
    {
        Id = id;
        Storey = storey;
    }
}
