namespace Straylight.Extensions.Vehicles.Files;

/// <summary>A part of a vehicle: one entity, made of pieces, that may move and may come off.</summary>
public struct VehiclePart
{
    public string Id;
    public VehiclePiece[] Pieces;

    /// <summary>Whether a hard knock where it sits takes it off.</summary>
    public bool Detaches;

    public VehicleMove Move;
}
