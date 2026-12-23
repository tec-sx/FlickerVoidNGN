namespace Straylight.Extensions.Props.Seats;

/// <summary>What somebody has to do with a seat.</summary>
public enum SeatStateType : byte
{
    None,

    /// <summary>On the way there; nobody else may take it.</summary>
    Coming,

    /// <summary>Sitting down, or seated.</summary>
    Seated,

    /// <summary>Getting up.</summary>
    Rising,
}
