using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>Somebody who takes a lift from one stop to another.</summary>
internal struct ElevatorRider
{
    public Entity Who;
    public int From;
    public int To;
    public RiderStageType Stage;

    /// <summary>Where it was told to go, which takes it out of the lift when it changes.</summary>
    public Vector3 Goal;

    /// <summary>The place it waits at before the door, or stands at in the cab.</summary>
    public int Place;

    /// <summary>Whether it is in the doorway, which one passes at a time.</summary>
    public bool IsPassing;
}
