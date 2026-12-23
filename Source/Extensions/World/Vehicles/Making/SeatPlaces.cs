using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Animation.Timelines;

namespace Straylight.Extensions.Vehicles.Making;

/// <summary>The named places of a vehicle that a timeline's hands, looks and steps go to, from its file's seats, doors and helpers.</summary>
internal static class SeatPlaces
{
    // A door's handle, in from its free edge and up its height.
    private const float HandleInset = 0.08f;
    private const float HandleHeight = 0.55f;

    public static ReachPlace[] Make(VehicleFile file, ModelPart[] parts)
    {
        List<ReachPlace> places = new List<ReachPlace>();
        for (int i = 0; i < file.Helpers.Length; i++)
        {
            ref readonly VehicleHelper helper = ref file.Helpers[i];
            Add(places, helper.Name, helper.Position, helper.Yaw);
        }

        for (int i = 0; i < file.Seats.Length; i++)
        {
            ref readonly VehicleSeat seat = ref file.Seats[i];
            Vector3 inward = seat.Sit - seat.Stand;
            float yaw = float.RadiansToDegrees(MathF.Atan2(inward.X, inward.Z));
            Add(places, seat.Id + ".Stand", seat.Stand, yaw);
            Add(places, seat.Id + ".Sit", seat.Sit, seat.Facing);
            int door = file.FindPart(seat.Door);
            if (door >= 0)
            {
                Vector3 handle = GetHandle(file, parts, door);
                Add(places, seat.Id + ".Handle", handle, 0);
            }

            if (seat.HasHands)
            {
                Add(places, seat.Id + ".Hand.Left", seat.LeftHand, seat.Facing);
                Add(places, seat.Id + ".Hand.Right", seat.RightHand, seat.Facing);
            }
        }

        return places.ToArray();
    }

    /// <summary>Where the vehicle itself is reached: the driver's door, else the middle of its side, from where the driver gets in.</summary>
    public static ReachPoint GetReach(VehicleFile file, ModelPart[] parts, in Bounds hull)
    {
        ReachPoint reach = new ReachPoint();
        reach.Point = hull.Center;
        int seat = file.FindDrivingSeat();
        if (seat < 0)
        {
            return reach;
        }

        reach.HasStand = true;
        reach.Stand = file.Seats[seat].Stand;
        int door = file.FindPart(file.Seats[seat].Door);
        if (door >= 0)
        {
            reach.Point = GetHandle(file, parts, door);
        }

        return reach;
    }

    // As far out as its hinge, for a door's mirror stands off it, by the edge farthest from that.
    private static Vector3 GetHandle(VehicleFile file, ModelPart[] parts, int door)
    {
        Vector3 pivot = file.Parts[door].Move.Pivot;
        Bounds box = parts[door].Bounds;
        Vector3 handle = new Vector3(pivot.X, box.Min.Y + HandleHeight * (box.Max.Y - box.Min.Y), box.Min.Z + HandleInset);
        if (box.Center.Z > pivot.Z)
        {
            handle.Z = box.Max.Z - HandleInset;
        }

        return handle;
    }

    private static void Add(List<ReachPlace> places, string name, Vector3 position, float yaw)
    {
        ReachPlace place = new ReachPlace();
        place.Name = name;
        place.Position = position;
        place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(yaw));
        places.Add(place);
    }
}
