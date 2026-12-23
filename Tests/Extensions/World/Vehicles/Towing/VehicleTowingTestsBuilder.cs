using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Towing;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Tests.Towing;

/// <summary>A preset that tows with the preset trailer straight behind it, its drawbar's eye at the hitch or so far back.</summary>
public sealed class VehicleTowingTestsBuilder : IDisposable
{
    public const string TrailerId = "00000000000000c2";

    private readonly string _name;
    private float _slope;
    private float _back;
    private bool _hung = true;

    public VehicleTowingTestsBuilder(string name = "Van")
    {
        _name = name;
    }

    public VehicleTableTestsBuilder World { get; } = new VehicleTableTestsBuilder();

    public VehicleTowing Towing
    {
        get
        {
            return World.Vehicles.Towing;
        }
    }

    public Entity Trailer
    {
        get
        {
            return World.Find(TrailerId);
        }
    }

    /// <summary>How far the eye is from the ball, in metres.</summary>
    public float Gap
    {
        get
        {
            return Vector3.Distance(PointOf(Trailer, VehicleTowing.TowHelper), PointOf(World.Vehicle, VehicleTowing.HitchHelper));
        }
    }

    /// <summary>How far the vehicle's nose is to the left of its trailer's, in degrees.</summary>
    public float Angle
    {
        get
        {
            float angle = Yaw(World.Vehicle) - Yaw(Trailer);
            return MathF.IEEERemainder(angle, 360);
        }
    }

    public VehicleTowingTestsBuilder OnASlope(float slope)
    {
        _slope = slope;
        return this;
    }

    public VehicleTowingTestsBuilder Unhitched(float back = 0.6f)
    {
        _hung = false;
        _back = back;
        return this;
    }

    public VehicleTowingTestsBuilder Build()
    {
        VehicleFile vehicle = ReadPreset(_name);
        VehicleFile trailer = ReadPreset("Trailer");
        Vector3 ball = vehicle.Helpers[vehicle.FindHelper(VehicleTowing.HitchHelper)].Position;
        Vector3 eye = trailer.Helpers[trailer.FindHelper(VehicleTowing.TowHelper)].Position;
        Vector3 along = Vector3.Normalize(new Vector3(0, _slope, 1));
        Vector3 place = along * (ball.Z - eye.Z - _back);
        string more = _hung ? ", \"trailer\": \"" + TrailerId + "\"" : "";
        World.WithRoad(_slope).WithVehicle(VehiclesExtension.Folder + _name + ".slvehicle", default, _slope, 0, more: more)
            .WithVehicle(VehiclesExtension.Trailer, place, _slope, 0, TrailerId);
        World.Build();
        World.SitDown();
        World.Run(2);
        return this;
    }

    public float Yaw(Entity vehicle)
    {
        Vector3 nose = Vector3.Transform(Vector3.UnitZ, World.Game.Transforms.GetWorldRotation(vehicle));
        return float.RadiansToDegrees(MathF.Atan2(nose.X, nose.Z));
    }

    public float LeanOf(Entity vehicle)
    {
        Vector3 up = Vector3.Transform(Vector3.UnitY, World.Game.Transforms.GetWorldRotation(vehicle));
        return float.RadiansToDegrees(MathF.Acos(Math.Clamp(up.Y, -1, 1)));
    }

    public Vector3 PlaceOf(Entity vehicle)
    {
        return World.Game.Transforms.GetWorldPosition(vehicle);
    }

    public void Dispose()
    {
        World.Dispose();
    }

    private Vector3 PointOf(Entity vehicle, string helper)
    {
        VehicleFile file = World.Vehicles.GetFile(vehicle);
        return Vector3.Transform(file.Helpers[file.FindHelper(helper)].Position, World.Game.Transforms.GetWorld(vehicle));
    }

    private static VehicleFile ReadPreset(string name)
    {
        Files.VehicleFileTestsBuilder reader = new Files.VehicleFileTestsBuilder();
        return reader.Read(Files.VehicleFileTestsBuilder.ReadPreset(name))!;
    }
}
