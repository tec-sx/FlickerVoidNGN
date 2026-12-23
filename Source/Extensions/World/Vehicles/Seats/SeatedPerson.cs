using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;

namespace Straylight.Extensions.Vehicles.Seats;

/// <summary>Someone in a seat, and what they get back as they leave it.</summary>
internal struct SeatedPerson
{
    public Vehicle Vehicle;
    public int Seat;

    /// <summary>What they stood under before.</summary>
    public Entity Parent;
    public bool HadBody;
    public BodyDescription Body;
}
