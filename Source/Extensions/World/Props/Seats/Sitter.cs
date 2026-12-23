using System.Numerics;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props.Seats;

/// <summary>Somebody with a seat: which it is, how far they are down on it, and their body's measure.</summary>
internal struct Sitter
{
    public Entity Prop;

    /// <summary>The seat by its number among the file's helpers.</summary>
    public int Seat;

    /// <summary>The animator's parameter that is 1 while they sit, kept for when the prop is gone.</summary>
    public string Parameter;
    public SeatStateType State;

    /// <summary>0 where they stand, 1 seated.</summary>
    public float Share;

    /// <summary>Their feet and the way they look, standing before the seat and seated.</summary>
    public Vector3 Stand;
    public float StandYaw;
    public Vector3 Sit;
    public float SitYaw;
    public SeatedBody Body;

    /// <summary>Down and placed, by the seat and the hips as they were then.</summary>
    public bool IsSettled;
    public Vector3 SeatPlace;
    public Vector3 Hips;
}
