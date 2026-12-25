namespace Straylight.Extensions.Architect.Plans;

/// <summary>
/// A stair from its storey to the next one: the middle of its first riser's foot (a spiral's centre) and the way one climbs there,
/// in degrees from +Z toward +X; its form and sizes. It counts its own steps from the height between the floors, none higher than
/// <see cref="Rise"/>, and cuts its own hole in the floor above. A first run or landing of 0 is worked out from the rest.
/// </summary>
public sealed class PlanStairs
{
    public const float DefaultWidth = 1.2f;
    public const float DefaultGap = 0.1f;
    public const float DefaultRise = 0.18f;
    public const float DefaultTread = 0.28f;
    public const float DefaultMargin = 0.1f;
    public const float DefaultHeadroom = 2.1f;

    public int Id;
    public StairsKindType Kind;

    /// <summary>Whether an L or U turns, and a spiral winds, to the right as one climbs; else to the left.</summary>
    public bool TurnsRight;

    /// <summary>Whether an L's corner is three wedge steps instead of a landing.</summary>
    public bool Winders;

    public float X;
    public float Z;
    public float Heading;
    public float Width = DefaultWidth;

    /// <summary>The metres of treads before the corner of an L or U; 0 for two even runs.</summary>
    public float FirstRun;

    /// <summary>How deep a landing is; never less than the stair is wide.</summary>
    public float Landing;

    /// <summary>What a U leaves between its two runs.</summary>
    public float Gap = DefaultGap;

    public float Rise = DefaultRise;
    public float Tread = DefaultTread;

    /// <summary>Whether it is plates one can stand under, instead of a block down to the floor.</summary>
    public bool Open;

    public RailSideType Railing = RailSideType.Both;
    public float Margin = DefaultMargin;
    public float Headroom = DefaultHeadroom;

    /// <summary>Whether a railing stands round its hole on the storey above.</summary>
    public bool HoleRailing = true;

    public PlanStairs(int id, float x, float z)
    {
        Id = id;
        X = x;
        Z = z;
    }

    public PlanStairs Copy()
    {
        return (PlanStairs)MemberwiseClone();
    }
}
