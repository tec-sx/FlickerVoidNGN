using System;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>The wheels of a vehicle: alike all round, on axles from the front to the rear.</summary>
public sealed class VehicleWheels
{
    public const int MostAxles = 4;

    public float Radius;
    public float Width;

    /// <summary>Kilograms times square metres about the axle.</summary>
    public float Inertia;

    /// <summary>How many metres of water over the ground they stand on its engine takes.</summary>
    public float Wade;

    /// <summary>What a left wheel looks like, its middle at 0 and its outer side toward +X; a right one is turned round.</summary>
    public VehiclePiece[] Pieces = Array.Empty<VehiclePiece>();

    public VehicleAxle[] Axles = Array.Empty<VehicleAxle>();

    /// <summary>How many wheels the axles have together.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Axles.Length; i++)
            {
                count += Axles[i].WheelCount;
            }

            return count;
        }
    }
}
