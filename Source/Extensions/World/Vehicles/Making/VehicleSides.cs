using System.Numerics;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Extensions.Vehicles.Making;

/// <summary>Which side of a vehicle something lies on, by where it is in the box round its hull.</summary>
internal readonly struct VehicleSides
{
    // Past this share of the half length from the middle it is the front or the rear.
    private const float EndShare = 0.3f;

    // Within this share of the half width of the middle it is on neither side.
    private const float MiddleShare = 0.25f;

    private readonly Vector3 _middle;
    private readonly Vector3 _half;

    public VehicleSides(in Bounds hull)
    {
        _middle = hull.Center;
        _half = hull.Extents;
    }

    /// <summary>The side a knock at the point lands on.</summary>
    public VehicleZoneType FindZone(Vector3 point)
    {
        float along = point.Z - _middle.Z;
        if (along > EndShare * _half.Z)
        {
            return VehicleZoneType.Front;
        }

        if (along < -EndShare * _half.Z)
        {
            return VehicleZoneType.Rear;
        }

        if (point.X > _middle.X)
        {
            return VehicleZoneType.Left;
        }

        return VehicleZoneType.Right;
    }

    /// <summary>The side a thing in the box belongs to; none for one that sits in the middle, such as a roof.</summary>
    public VehicleZoneType FindZone(in Bounds box)
    {
        if (box.IsEmpty)
        {
            return VehicleZoneType.None;
        }

        Vector3 middle = box.Center;
        VehicleZoneType zone = FindZone(middle);
        bool across = zone == VehicleZoneType.Left || zone == VehicleZoneType.Right;
        float aside = middle.X - _middle.X;
        if (across && aside * aside < MiddleShare * MiddleShare * _half.X * _half.X)
        {
            return VehicleZoneType.None;
        }

        return zone;
    }
}
