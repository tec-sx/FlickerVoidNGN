using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Water;
using Straylight.Extensions.Water.Floats;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Wading;

/// <summary>
/// What stands on wheels in the water of the Water extension: it is borne and held back as far as it is under, leaves a wake, and
/// one deeper in than its file's <c>wade</c> is flooded and pulls no more until it stands in less. No clock drains or drowns it.
/// </summary>
internal sealed class VehicleWading
{
    // A shut car all but floats and then goes down.
    private const float Buoyancy = 0.85f;
    private const float LinearDrag = 0.8f;
    private const float AngularDrag = 0.5f;

    // The share of the depth that floods it under which it is dry again, so that waves do not have it stall and start.
    private const float Dries = 0.8f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private WaterExtension? _water;

    public VehicleWading(Game game, VehicleTable vehicles)
    {
        _game = game;
        _vehicles = vehicles;
    }

    /// <summary>Once a frame for each that is awake.</summary>
    public void Follow(Vehicle vehicle)
    {
        if (_water is null && !_game.Modules.TryGet(out _water))
        {
            return;
        }

        Vector3 place = _game.Transforms.GetWorldPosition(vehicle.Entity);
        WaterSample water;
        float deep = 0;
        if (_water!.Waters.TrySample(place, out water))
        {
            deep = water.Height - place.Y;
        }

        bool isWet = deep > 0;
        if (isWet && !vehicle.IsWet)
        {
            FloatDescription description = FloatDescription.Default();
            description.Buoyancy = Buoyancy;
            description.LinearDrag = LinearDrag;
            description.AngularDrag = AngularDrag;
            _water.Floats.AddOwned(vehicle.Entity, in description);
        }
        else if (!isWet && vehicle.IsWet)
        {
            _water.Floats.Remove(vehicle.Entity);
        }

        vehicle.IsWet = isWet;
        float floods = vehicle.File.Wheels.Wade;
        if (vehicle.IsFlooded)
        {
            floods *= Dries;
        }

        bool isFlooded = deep > floods;
        if (isFlooded == vehicle.IsFlooded)
        {
            return;
        }

        vehicle.IsFlooded = isFlooded;
        _vehicles.StartOrStop(vehicle);
        if (isFlooded)
        {
            VehicleEvent told = new VehicleEvent(vehicle.Entity, VehicleEventType.Flooded, Entity.None, 0, 0);
            _vehicles.Tell(in told);
        }
    }

    /// <summary>It goes, or is made anew: the water lets go of it.</summary>
    public void Forget(Vehicle vehicle)
    {
        if (vehicle.IsWet)
        {
            _water!.Floats.Remove(vehicle.Entity);
            vehicle.IsWet = false;
        }
    }
}
