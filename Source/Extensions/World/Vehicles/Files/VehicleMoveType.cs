namespace Straylight.Extensions.Vehicles.Files;

/// <summary>What turns a part.</summary>
public enum VehicleMoveType : byte
{
    None,

    /// <summary>The door of a seat.</summary>
    Door,

    /// <summary>What is steered: the wheel in the driver's hands, a fork.</summary>
    Steer,

    /// <summary>To and fro while it rains and someone sits inside.</summary>
    Wiper,
}
