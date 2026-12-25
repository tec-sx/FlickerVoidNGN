using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Vehicles.Driving;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Framework;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Vehicles.Routes;

/// <summary>
/// Drives a vehicle along its route as a careful driver would, by the same throttle, wheel and brake: it aims at a place on the rail
/// ahead, slows for bends and for the end of an open rail, blinks before it turns, and stops for whoever and whatever stands in its
/// way for as long as they do.
/// </summary>
internal sealed class RouteFollower
{
    // In metres a second squared: what it brakes by, and how hard it is pressed aside in a bend.
    private const float Braking = 3;
    private const float Aside = 2.5f;

    // How far ahead it aims: so many metres and so many seconds of its speed.
    private const float AimsFrom = 3;
    private const float AimSeconds = 0.6f;

    // The rail ahead is looked at in so many pieces of at least this length.
    private const int Pieces = 8;
    private const float LeastPiece = 1.2f;

    // It stops this far from what is in its way, and leaves so much room beside itself.
    private const float Gap = 1.6f;
    private const float Beside = 0.2f;

    // A person without a body is as wide as this.
    private const float PersonRadius = 0.35f;

    // The balls it looks with start so far ahead of its own hull.
    private const float Skin = 0.05f;

    // In metres: how much higher than the ground what is in the way stands, and how close to the end of its rail it has arrived.
    private const float Clear = 0.25f;
    private const float Arrives = 0.6f;

    // It blinks before a bend of 30 degrees.
    private const float BlinkAngle = 0.52f;

    private const float PullOfError = 0.45f;
    private const float BrakeOfError = 0.3f;
    private const float Standing = 0.15f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;

    public RouteFollower(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
    }

    /// <summary>What its driver would ask now; the route is over once it stands at the end of an open rail.</summary>
    public void Ask(Vehicle vehicle)
    {
        RailTable rails = _game.Rails;
        Rail? rail = rails.Get(vehicle.Route);
        if (rail is null)
        {
            _vehicles.EndRoute(vehicle, false);
            return;
        }

        Matrix4x4 world = _game.Transforms.GetWorld(vehicle.Entity);
        float speed = _vehicles.GetSpeed(vehicle.Entity);
        float nose = vehicle.Model.Hull.Max.Z;
        Vector3 middle = world.Translation;
        float distance = rails.FindNearest(vehicle.Route, middle);
        float reach = (speed * speed / (2 * Braking)) + Gap + LeastPiece;
        float piece = MathF.Max(reach / Pieces, LeastPiece);

        float wanted = vehicle.RouteSpeed;
        float turning = Look(vehicle, rail, distance, piece, ref wanted);
        float free = FindFree(vehicle, distance + nose, piece);
        wanted = MathF.Min(wanted, SpeedToStopIn(free - Gap));
        if (!rail.IsClosed)
        {
            float left = rail.Length - distance;
            wanted = MathF.Min(wanted, SpeedToStopIn(left));
            if (left < Arrives && MathF.Abs(speed) < Standing)
            {
                _vehicles.EndRoute(vehicle, true);
                return;
            }
        }

        Blink(vehicle, turning);
        VehicleControls controls = new VehicleControls();
        controls.Steer = Steer(vehicle, in world, distance, speed);
        float error = wanted - speed;
        if (wanted < Standing)
        {
            controls.Brake = 1;
        }
        else if (error > 0)
        {
            controls.Throttle = MathF.Min(error * PullOfError, 1);
        }
        else
        {
            controls.Brake = MathF.Min(-error * BrakeOfError, 1);
        }

        vehicle.Controls = controls;
    }

    private static float SpeedToStopIn(float distance)
    {
        return MathF.Sqrt(2 * Braking * MathF.Max(distance, 0));
    }

    // Slows for the bends ahead, each no faster than it is taken, given the way left to brake; answers how far the rail turns, left above 0.
    private float Look(Vehicle vehicle, Rail rail, float distance, float piece, ref float wanted)
    {
        Vector3 before = _game.Rails.GetWorldDirection(vehicle.Route, distance);
        float turned = 0;
        for (int i = 1; i <= Pieces; i++)
        {
            float ahead = i * piece;
            if (!rail.IsClosed && distance + ahead > rail.Length)
            {
                break;
            }

            Vector3 way = _game.Rails.GetWorldDirection(vehicle.Route, distance + ahead);
            float angle = MathF.Atan2((before.Z * way.X) - (before.X * way.Z), (before.X * way.X) + (before.Z * way.Z));
            turned += angle;
            before = way;
            float bend = MathF.Abs(angle) / piece;
            if (bend > 1e-4f)
            {
                float taken = Aside / bend;
                float allowed = MathF.Sqrt(taken + (2 * Braking * (ahead - piece)));
                wanted = MathF.Min(wanted, allowed);
            }
        }

        return turned;
    }

    // How the wheel is turned to pass through the place on the rail ahead: the circle that leaves the rear axle straight and meets it.
    private float Steer(Vehicle vehicle, in Matrix4x4 world, float distance, float speed)
    {
        VehicleFile file = vehicle.File;
        float front = float.MinValue;
        float rear = float.MaxValue;
        float most = 0;
        for (int i = 0; i < file.Wheels.Axles.Length; i++)
        {
            front = MathF.Max(front, file.Wheels.Axles[i].Z);
            rear = MathF.Min(rear, file.Wheels.Axles[i].Z);
            most = MathF.Max(most, file.Wheels.Axles[i].Steer);
        }

        if (most == 0)
        {
            return 0;
        }

        float aim = AimsFrom + (AimSeconds * MathF.Abs(speed));
        Vector3 point = _game.Rails.GetWorldPoint(vehicle.Route, distance + aim);
        Matrix4x4 back;
        Matrix4x4.Invert(world, out back);
        Vector3 local = Vector3.Transform(point, back);
        local.Z -= rear;
        float across = (local.X * local.X) + (local.Z * local.Z);
        if (across < 0.01f)
        {
            return 0;
        }

        float angle = MathF.Atan(2 * local.X * (front - rear) / across);
        float share = -angle / float.DegreesToRadians(most);
        return Math.Clamp(share / DriveShaping.GetLock(speed, file.Drive), -1, 1);
    }

    // How many metres ahead of its nose are free, as far as it looks.
    private float FindFree(Vehicle vehicle, float from, float piece)
    {
        Bounds hull = vehicle.Model.Hull;
        float half = hull.Extents.X + Beside;
        float height = MathF.Max((hull.Min.Y + hull.Max.Y) / 2, Clear * 2);
        float radius = MathF.Min(half, height - Clear);
        float aside = half - radius;
        LayerMask layers = LayerMask.Of(PhysicsLayerType.Moving).With(PhysicsLayerType.Character);
        Vector3 up = new Vector3(0, height, 0);
        from += radius + Skin;
        Vector3 start = _game.Rails.GetWorldPoint(vehicle.Route, from) + up;
        float free = radius;
        float behind = 2 * radius;
        for (int i = 1; i <= Pieces; i++)
        {
            Vector3 end = _game.Rails.GetWorldPoint(vehicle.Route, from + (i * piece)) + up;
            Vector3 way = end - start;
            float length = way.Length();
            if (length < 0.01f)
            {
                return float.MaxValue;
            }

            way /= length;
            Vector3 left = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, way)) * aside;
            float met = MathF.Min(Cast(vehicle, start + left, way, radius, length, layers), Cast(vehicle, start - left, way, radius, length, layers));
            met = MathF.Min(met, FindPerson(start, way, half, behind, length));
            if (met < length)
            {
                return free + met;
            }

            behind = 0;
            free += length;
            start = end;
        }

        return float.MaxValue;
    }

    private float Cast(Vehicle vehicle, Vector3 start, Vector3 way, float radius, float length, LayerMask layers)
    {
        Ray ray = new Ray(start, way);
        RayHit hit;
        if (_game.Physics.SphereCast(in ray, radius, length, layers, out hit) && hit.Entity != vehicle.Entity)
        {
            return hit.Distance;
        }

        return float.MaxValue;
    }

    // People walk without a body where a game gives them none; those who sit in a vehicle are not in the way.
    private float FindPerson(Vector3 start, Vector3 way, float half, float behind, float length)
    {
        MoverTable movers = _game.Navigation.Movers;
        ReadOnlySpan<Entity> people = movers.Entities;
        float nearest = float.MaxValue;
        float wide = half + PersonRadius;
        for (int i = 0; i < people.Length; i++)
        {
            Vector3 offset = _game.Transforms.GetWorldPosition(people[i]) - start;
            float along = Vector3.Dot(offset, way);
            if (along < -behind || along > length || along > nearest)
            {
                continue;
            }

            Vector3 off = offset - (way * along);
            Vector2 flat = new Vector2(off.X, off.Z);
            if (flat.LengthSquared() < wide * wide && MathF.Abs(off.Y) < 2 && !_vehicles.Seats.IsSeated(people[i]))
            {
                nearest = MathF.Max(along - PersonRadius, 0);
            }
        }

        return nearest;
    }

    private void Blink(Vehicle vehicle, float turning)
    {
        IndicatorType wanted = IndicatorType.None;
        if (turning > BlinkAngle)
        {
            wanted = IndicatorType.Left;
        }
        else if (turning < -BlinkAngle)
        {
            wanted = IndicatorType.Right;
        }

        _vehicles.Lamps.SetIndicators(vehicle.Entity, wanted);
    }
}
