using System;
using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;

namespace Straylight.Extensions.Vehicles.Towing;

/// <summary>
/// Which vehicle tows which: a trailer is one whose file has the helper <c>Tow</c>, the eye of its drawbar, and hangs by it as on a
/// ball at the helper <c>Hitch</c> of the vehicle that pulls it. It brakes, blinks and shines as that one does. Going back the
/// driver steers the trailer, not the wheels: with the wheel let go it follows straight.
/// </summary>
public sealed class VehicleTowing
{
    public const string HitchHelper = "Hitch";
    public const string TowHelper = "Tow";

    /// <summary>In metres: how near the eye must be to the ball.</summary>
    public const float Reach = 1.5f;

    /// <summary>In metres: how near a trailer is told of, though out of reach.</summary>
    public const float Near = 5;

    /// <summary>In metres a second: the most at which a driver hangs a trailer on or lets it go.</summary>
    public const float Slow = 1.5f;

    // How sharp an angle the driver holds the trailer at with the wheel over, in radians and in the share of the lock that takes, and
    // how fast it is brought there: by this share of what is left a metre.
    private const float Sharpest = 0.45f;
    private const float LockShare = 0.7f;
    private const float Hold = 0.9f;

    // In metres a second: how fast it rolls back for the trailer to be what is steered.
    private const float RollsBack = 0.3f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;

    internal VehicleTowing(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
    }

    public static bool IsTrailer(VehicleFile file)
    {
        return file.FindHelper(TowHelper) >= 0;
    }

    /// <summary>What it tows, or none.</summary>
    public Entity GetTrailer(Entity vehicle)
    {
        return _vehicles.Get(vehicle).Trailer;
    }

    /// <summary>What tows it, or none.</summary>
    public Entity GetTractor(Entity trailer)
    {
        return _vehicles.Get(trailer).Tractor;
    }

    /// <summary>The nearest trailer whose eye is within reach of the vehicle's ball, or none; none for one that cannot tow or tows already.</summary>
    public Entity FindTrailer(Entity vehicle)
    {
        float distance;
        Entity trailer = FindNearest(vehicle, out distance);
        if (trailer.IsNone || !CanHitch(trailer, vehicle, out distance))
        {
            return Entity.None;
        }

        return trailer;
    }

    /// <summary>
    /// What a driver can do about a trailer now, or why not; the trailer is the one it tows, else the nearest one near, or none. One
    /// out of reach is not told of as the vehicle drives by.
    /// </summary>
    public HitchStateType GetHitchState(Entity vehicle, out Entity trailer)
    {
        float speed = _vehicles.GetSpeed(vehicle);
        bool slow = MathF.Abs(speed) <= Slow;
        Vehicle pulls = _vehicles.Get(vehicle);
        trailer = pulls.Trailer;
        if (!trailer.IsNone)
        {
            return slow ? HitchStateType.Hitched : HitchStateType.TooFast;
        }

        float distance;
        trailer = FindNearest(vehicle, out distance);
        if (trailer.IsNone || (!slow && distance > Reach))
        {
            trailer = Entity.None;
            return HitchStateType.NoTrailer;
        }

        if (pulls.File.FindHelper(HitchHelper) < 0)
        {
            return HitchStateType.NoBall;
        }

        Vehicle pulled = _vehicles.Get(trailer);
        if (!pulled.Tractor.IsNone)
        {
            return HitchStateType.Taken;
        }

        if (pulled.IsOverturned)
        {
            return HitchStateType.Overturned;
        }

        if (distance > Reach)
        {
            return HitchStateType.TooFar;
        }

        return slow ? HitchStateType.Ready : HitchStateType.TooFast;
    }

    /// <summary>
    /// Lifts the trailer's eye onto the vehicle's ball, the trailer turned about its wheels to reach it; false when they are farther
    /// apart than <see cref="Reach"/>, either is taken, or the files have no such helpers.
    /// </summary>
    public bool Hitch(Entity trailer, Entity vehicle)
    {
        float distance;
        if (!CanHitch(trailer, vehicle, out distance))
        {
            return false;
        }

        Vector3 ball = GetBall(vehicle);
        VehicleFile file = _vehicles.GetFile(trailer);
        Vector3 eye = file.Helpers[file.FindHelper(TowHelper)].Position;
        Vector3 axle = GetAxle(file);
        Vector3 ahead = ball - _vehicles.ToWorld(trailer, axle);
        Quaternion level = FaceAlong(eye - axle);
        Quaternion rotation = FaceAlong(ahead) * Quaternion.Conjugate(level);
        Place(trailer, vehicle, ball - Vector3.Transform(eye, rotation), rotation);
        Join(trailer, vehicle);
        VehicleEvent told = new VehicleEvent(vehicle, VehicleEventType.Hitched, trailer, 0, 0);
        _vehicles.Tell(in told);
        return true;
    }

    /// <summary>Lets a trailer go where it stands, by itself or by what tows it; one that hangs on nothing is left alone.</summary>
    public void Unhitch(Entity vehicle)
    {
        Vehicle row = _vehicles.Get(vehicle);
        if (row.Tractor.IsNone)
        {
            if (!row.Trailer.IsNone)
            {
                Unhitch(row.Trailer);
            }

            return;
        }

        VehicleEvent told = new VehicleEvent(row.Tractor, VehicleEventType.Unhitched, vehicle, 0, 0);
        _vehicles.Tell(in told);
        Part(row);
    }

    /// <summary>Hangs a trailer on again that hung there before, straight behind, once either was put somewhere else or made anew.</summary>
    internal void HitchStraight(Entity trailer, Entity vehicle)
    {
        VehicleFile file = _vehicles.GetFile(trailer);
        int tow = file.FindHelper(TowHelper);
        if (tow < 0 || _vehicles.GetFile(vehicle).FindHelper(HitchHelper) < 0)
        {
            return;
        }

        Quaternion rotation = _game.Transforms.GetWorldRotation(vehicle);
        Vector3 eye = Vector3.Transform(file.Helpers[tow].Position, rotation);
        Place(trailer, vehicle, GetBall(vehicle) - eye, rotation);
        Join(trailer, vehicle);
    }

    /// <summary>Ends what holds the two together and tells nobody, as either goes or is put somewhere else.</summary>
    internal void Part(Vehicle vehicle)
    {
        if (!vehicle.Trailer.IsNone)
        {
            Part(_vehicles.Get(vehicle.Trailer));
            return;
        }

        if (vehicle.Tractor.IsNone)
        {
            return;
        }

        _game.Physics.Joints.Remove(vehicle.Coupling);
        Vehicle tractor = _vehicles.Get(vehicle.Tractor);
        tractor.Trailer = Entity.None;
        tractor.IsUsed = true;
        vehicle.IsUsed = true;
        vehicle.Tractor = Entity.None;
        vehicle.IsBraking = false;
        vehicle.Indicators = IndicatorType.None;
        vehicle.HeadOn = false;
        _vehicles.Lamps.Refresh(vehicle);
    }

    /// <summary>
    /// The lock that brings the trailer to the angle the driver asks for as they go back, and as it is asked when they go ahead or tow
    /// nothing. Pushed from the front a trailer folds up by itself: its angle grows by its sine over the drawbar's length a metre, and
    /// this turns the vehicle under it by so much more or less.
    /// </summary>
    internal float SteerBack(Vehicle vehicle, float speed, out bool backs)
    {
        float asked = vehicle.Controls.Steer;
        backs = !vehicle.Trailer.IsNone && (speed < -RollsBack || (vehicle.Controls.Throttle < 0 && speed < RollsBack));
        if (!backs)
        {
            return asked;
        }

        VehicleFile file = vehicle.File;
        VehicleFile trailer = _vehicles.GetFile(vehicle.Trailer);
        VehicleAxle[] axles = file.Wheels.Axles;
        float rear = axles[axles.Length - 1].Z;
        float wheelbase = axles[0].Z - rear;
        float overhang = rear - file.Helpers[file.FindHelper(HitchHelper)].Position.Z;
        float drawbar = trailer.Helpers[trailer.FindHelper(TowHelper)].Position.Z - GetAxle(trailer).Z;
        float most = float.DegreesToRadians(axles[0].Steer);
        if (most <= 0 || drawbar <= 0 || wheelbase <= 0)
        {
            return asked;
        }

        float held = LockShare * MathF.Tan(most) * drawbar / wheelbase;
        float sharpest = MathF.Min(Sharpest, MathF.Asin(MathF.Min(held, 1)));
        float wanted = -Math.Clamp(asked, -1, 1) * sharpest;
        float angle = GetAngle(vehicle);
        float share = 1 + (overhang / drawbar * MathF.Cos(angle));
        float turn = wheelbase / MathF.Max(share, 0.5f) * ((MathF.Sin(angle) / drawbar) + (Hold * (angle - wanted)));
        return Math.Clamp(-MathF.Atan(turn) / most, -1, 1);
    }

    /// <summary>How far to the left of its trailer's nose the vehicle's points, in radians.</summary>
    internal float GetAngle(Vehicle vehicle)
    {
        Quaternion rotation = _game.Transforms.GetWorldRotation(vehicle.Entity);
        Vector3 nose = Vector3.Transform(Vector3.UnitZ, _game.Transforms.GetWorldRotation(vehicle.Trailer));
        Vector3 own = Vector3.Transform(nose, Quaternion.Conjugate(rotation));
        return -MathF.Atan2(own.X, own.Z);
    }

    // The trailer near whose eye is nearest to the ball, or to the middle of what has none; one that hangs on another only when none is free.
    private Entity FindNearest(Entity vehicle, out float distance)
    {
        Entity nearest = Entity.None;
        distance = Near;
        bool free = false;
        VehicleFile file = _vehicles.GetFile(vehicle);
        int hitch = file.FindHelper(HitchHelper);
        Vector3 ball = hitch < 0 ? Vector3.Zero : file.Helpers[hitch].Position;
        ball = _vehicles.ToWorld(vehicle, ball);
        ReadOnlySpan<Entity> all = _vehicles.Entities;
        for (int i = 0; i < all.Length; i++)
        {
            Vehicle other = _vehicles.Get(all[i]);
            int tow = other.File.FindHelper(TowHelper);
            if (tow < 0 || all[i] == vehicle)
            {
                continue;
            }

            Vector3 eye = _vehicles.ToWorld(all[i], other.File.Helpers[tow].Position);
            float away = Vector3.Distance(eye, ball);
            bool hangs = !other.Tractor.IsNone;
            if (away > Near || (free && hangs) || (away >= distance && (free || hangs)))
            {
                continue;
            }

            nearest = all[i];
            distance = away;
            free = !hangs;
        }

        return nearest;
    }

    private bool CanHitch(Entity trailer, Entity vehicle, out float distance)
    {
        distance = 0;
        Vehicle pulled = _vehicles.Get(trailer);
        Vehicle pulls = _vehicles.Get(vehicle);
        int tow = pulled.File.FindHelper(TowHelper);
        bool free = pulled.Tractor.IsNone && pulls.Trailer.IsNone && pulls.Tractor.IsNone;
        if (trailer == vehicle || !free || tow < 0 || pulls.File.FindHelper(HitchHelper) < 0 || IsTrailer(pulls.File))
        {
            return false;
        }

        Vector3 eye = _vehicles.ToWorld(trailer, pulled.File.Helpers[tow].Position);
        distance = Vector3.Distance(eye, GetBall(vehicle));
        return distance <= Reach;
    }

    private Vector3 GetBall(Entity vehicle)
    {
        VehicleFile file = _vehicles.GetFile(vehicle);
        return _vehicles.ToWorld(vehicle, file.Helpers[file.FindHelper(HitchHelper)].Position);
    }

    // The middle of its wheels, which stays where it is as the drawbar is lifted.
    private static Vector3 GetAxle(VehicleFile file)
    {
        VehicleAxle[] axles = file.Wheels.Axles;
        float along = 0;
        for (int i = 0; i < axles.Length; i++)
        {
            along += axles[i].Z / axles.Length;
        }

        return new Vector3(0, file.Wheels.Radius, along);
    }

    // The turn that brings +Z along the way with no roll.
    private static Quaternion FaceAlong(Vector3 way)
    {
        float yaw = MathF.Atan2(way.X, way.Z);
        float flat = MathF.Sqrt((way.X * way.X) + (way.Z * way.Z));
        float pitch = -MathF.Atan2(way.Y, flat);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch);
    }

    private void Place(Entity trailer, Entity vehicle, Vector3 position, Quaternion rotation)
    {
        PhysicsManager physics = _game.Physics;
        physics.SetPlace(trailer, position, rotation);
        physics.SetVelocity(trailer, physics.GetVelocity(vehicle));
        physics.SetAngularVelocity(trailer, Vector3.Zero);
    }

    private void Join(Entity trailer, Entity vehicle)
    {
        Vehicle pulled = _vehicles.Get(trailer);
        Vehicle pulls = _vehicles.Get(vehicle);
        Vector3 eye = pulled.File.Helpers[pulled.File.FindHelper(TowHelper)].Position;
        pulled.Coupling = _game.Physics.Joints.AddBall(trailer, vehicle, eye);
        pulled.Tractor = vehicle;
        pulls.Trailer = trailer;
        pulled.IsUsed = true;
        pulls.IsUsed = true;
        _game.Physics.Wake(trailer);
        _game.Physics.Wake(vehicle);
        _vehicles.Lamps.Refresh(pulls);
    }
}
