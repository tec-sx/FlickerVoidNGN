using System;
using System.Globalization;
using System.Numerics;

using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Core.Vehicles;

/// <summary>What of a vehicle is taken hold of in the view: a wheel, the middle of its mass or a seat.</summary>
public struct VehicleHandle
{
    public const string MassId = "mass";

    private const string AxlePrefix = "axle.";
    private const string SeatPrefix = "seat.";

    public VehicleHandleType Type;

    /// <summary>The axle's or the seat's number.</summary>
    public int Index;

    /// <summary>1 for a wheel on the left, -1 for one on the right.</summary>
    public float Side;

    public static string GetAxleId(int axle)
    {
        return AxlePrefix + axle.ToString(CultureInfo.InvariantCulture);
    }

    public static string GetSeatId(in VehicleSeat seat)
    {
        return SeatPrefix + seat.Id;
    }

    public static int GetCount(VehicleFile file)
    {
        return (file.Wheels.Axles.Length * 2) + 1 + file.Seats.Length;
    }

    /// <summary>The handles in turn: each axle's two wheels, the mass, the seats.</summary>
    public static VehicleHandle Get(VehicleFile file, int number)
    {
        VehicleHandle handle = default;
        int wheels = file.Wheels.Axles.Length * 2;
        if (number < wheels)
        {
            handle.Type = VehicleHandleType.Wheel;
            handle.Index = number / 2;
            handle.Side = 1 - ((number % 2) * 2);
            return handle;
        }

        if (number == wheels)
        {
            handle.Type = VehicleHandleType.Mass;
            return handle;
        }

        handle.Type = VehicleHandleType.Seat;
        handle.Index = number - wheels - 1;
        return handle;
    }

    /// <summary>The id of its row in the outliner.</summary>
    public readonly string GetId(VehicleFile file)
    {
        if (Type == VehicleHandleType.Wheel)
        {
            return GetAxleId(Index);
        }

        if (Type == VehicleHandleType.Seat)
        {
            return GetSeatId(in file.Seats[Index]);
        }

        return MassId;
    }

    public readonly Vector3 GetPlace(VehicleFile file)
    {
        if (Type == VehicleHandleType.Wheel)
        {
            VehicleAxle axle = file.Wheels.Axles[Index];
            float outside = axle.HalfTrack + (file.Wheels.Width / 2);
            return new Vector3(outside * Side, file.Wheels.Radius, axle.Z);
        }

        if (Type == VehicleHandleType.Seat)
        {
            return file.Seats[Index].Sit;
        }

        return file.CenterOfMass;
    }

    /// <summary>
    /// Moves it to the place: a wheel along the vehicle, or across it with the whole width following, the mass up and along, a seat
    /// over the floor with where one stands beside it.
    /// </summary>
    public readonly void Move(VehicleFile file, Vector3 place, bool across)
    {
        if (Type == VehicleHandleType.Seat)
        {
            ref VehicleSeat seat = ref file.Seats[Index];
            Vector3 way = new Vector3(Round(place.X), seat.Sit.Y, Round(place.Z)) - seat.Sit;
            seat.Sit += way;
            seat.Stand.Z += way.Z;
            return;
        }

        if (Type == VehicleHandleType.Mass)
        {
            float height = Round(place.Y);
            file.CenterOfMass.Y = MathF.Max(height, 0.05f);
            file.CenterOfMass.Z = Round(place.Z);
            return;
        }

        if (!across)
        {
            VehicleReshape.MoveAxle(file, Index, Round(place.Z));
            return;
        }

        float half = file.Wheels.Axles[Index].HalfTrack;
        float wanted = (place.X * Side) - (file.Wheels.Width / 2);
        if (half > 0 && wanted > 0)
        {
            VehicleReshape.SetWidth(file, VehicleReshape.GetWidth(file) * wanted / half);
        }
    }

    private static float Round(float metres)
    {
        return MathF.Round(metres, 2);
    }
}
