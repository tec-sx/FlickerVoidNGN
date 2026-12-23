using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Vehicles.Seats;

/// <summary>Finds where a person getting out of a vehicle can stand: never in a wall, over a drop or on the far side of a fence.</summary>
internal sealed class ExitFinder
{
    // The room a person takes, clear of the ground so a step or a slope is none, and how far over or under a stand its ground may be.
    private const float HalfWidth = 0.25f;
    private const float Clear = 0.3f;
    private const float Height = 1.6f;
    private const float GroundReach = 1;
    private const float LeastFlat = 0.7f;

    // Round the vehicle, this far off its hull.
    private const int RoundPoints = 8;
    private const float RoundDistance = 0.9f;

    // Under this it lies on its side or its roof.
    private const float Upright = 0.5f;

    private static readonly LayerMask Standing = LayerMask.Of(PhysicsLayerType.Static).With(PhysicsLayerType.Moving).With(PhysicsLayerType.Loose);
    private static readonly LayerMask InTheWay = Standing.With(PhysicsLayerType.Character);

    private readonly PhysicsManager _physics;
    private readonly TransformManager _transforms;
    private readonly Entity[] _found = new Entity[16];

    public ExitFinder(PhysicsManager physics, TransformManager transforms)
    {
        _physics = physics;
        _transforms = transforms;
    }

    public bool TryFind(Vehicle vehicle, int seat, Entity who, out Vector3 position, out Quaternion rotation)
    {
        VehicleSeat[] seats = vehicle.File.Seats;
        Vector3 sit = seats[seat].Sit;
        Matrix4x4 frame = GetFrame(vehicle);
        if (TryStand(vehicle, who, in frame, seats[seat].Stand, sit, out position, out rotation))
        {
            return true;
        }

        uint tried = 1u << seat;
        for (int i = 1; i < seats.Length; i++)
        {
            int next = FindNearest(seats, seats[seat].Stand, tried);
            tried |= 1u << next;
            if (TryStand(vehicle, who, in frame, seats[next].Stand, sit, out position, out rotation))
            {
                return true;
            }
        }

        Bounds hull = vehicle.Model.Hull;
        for (int i = 0; i < RoundPoints; i++)
        {
            float angle = MathF.Tau * i / RoundPoints;
            float along = MathF.Round(MathF.Cos(angle));
            float across = MathF.Round(MathF.Sin(angle));
            Vector3 stand = new Vector3(hull.Center.X, 0, hull.Center.Z);
            stand.X += across * (hull.Extents.X + RoundDistance);
            stand.Z += along * (hull.Extents.Z + RoundDistance);
            if (TryStand(vehicle, who, in frame, stand, sit, out position, out rotation))
            {
                return true;
            }
        }

        return false;
    }

    // Where the vehicle is, as it stands; one lying on its side or roof is taken as upright on what it lies on.
    private Matrix4x4 GetFrame(Vehicle vehicle)
    {
        Matrix4x4 world = _transforms.GetWorld(vehicle.Entity);
        Vector3 up = Vector3.TransformNormal(Vector3.UnitY, world);
        if (up.Y > Upright)
        {
            return world;
        }

        Bounds hull = vehicle.Model.Hull;
        Bounds lying = hull.Transform(in world);
        Vector3 nose = Vector3.TransformNormal(Vector3.UnitZ, world);
        float yaw = MathF.Atan2(nose.X, nose.Z);
        Matrix4x4 frame = Matrix4x4.CreateRotationY(yaw);
        Vector3 middle = lying.Center;
        Vector3 off = Vector3.TransformNormal(hull.Center, frame);
        frame.Translation = new Vector3(middle.X - off.X, lying.Min.Y, middle.Z - off.Z);
        return frame;
    }

    private bool TryStand(Vehicle vehicle, Entity who, in Matrix4x4 frame, Vector3 stand, Vector3 sit, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.Transform(stand, frame);
        Vector3 seat = Vector3.Transform(sit, frame);
        Vector3 away = position - seat;
        float yaw = MathF.Atan2(away.X, away.Z);
        rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        Vector3 above = position + new Vector3(0, GroundReach, 0);
        Ray down = new Ray(above, -Vector3.UnitY);
        RayHit ground;
        if (!_physics.Raycast(in down, 2 * GroundReach, Standing, out ground) || ground.Normal.Y < LeastFlat || !Holds(ground.Entity))
        {
            return false;
        }

        position = ground.Point;
        return HasRoom(vehicle.Entity, who, position) && IsBeside(vehicle.Entity, position, seat);
    }

    // Loose things and other vehicles are nothing to stand on.
    private bool Holds(Entity ground)
    {
        return _physics.HasBody(ground) && _physics.GetKind(ground) != BodyKindType.Dynamic;
    }

    private bool HasRoom(Entity vehicle, Entity who, Vector3 feet)
    {
        Bounds room = new Bounds(feet + new Vector3(-HalfWidth, Clear, -HalfWidth), feet + new Vector3(HalfWidth, Height, HalfWidth));
        int count = _physics.Overlap(in room, InTheWay, _found);
        for (int i = 0; i < count; i++)
        {
            if (_found[i] != vehicle && _found[i] != who && _physics.HasBody(_found[i]))
            {
                return false;
            }
        }

        return true;
    }

    // Whether nothing but the vehicle is between the place and the seat.
    private bool IsBeside(Entity vehicle, Vector3 feet, Vector3 seat)
    {
        Vector3 from = feet + new Vector3(0, (Clear + Height) / 2, 0);
        Vector3 way = new Vector3(seat.X, from.Y, seat.Z) - from;
        float distance = way.Length();
        if (distance < HalfWidth)
        {
            return true;
        }

        Ray ray = new Ray(from, way / distance);
        RayHit hit;
        return !_physics.Raycast(in ray, distance, Standing, out hit) || hit.Entity == vehicle;
    }

    private static int FindNearest(VehicleSeat[] seats, Vector3 stand, uint tried)
    {
        int nearest = -1;
        float least = float.MaxValue;
        for (int i = 0; i < seats.Length; i++)
        {
            float distance = Vector3.DistanceSquared(seats[i].Stand, stand);
            if ((tried & (1u << i)) == 0 && distance < least)
            {
                least = distance;
                nearest = i;
            }
        }

        return nearest;
    }
}
