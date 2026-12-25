using System;
using System.Collections.Generic;
using Straylight.Extensions.Vehicles.Driving;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Rules;
using Straylight.Framework;

namespace Straylight.Extensions.Vehicles;

/// <summary>
/// Vehicles on wheels as an extension a game lists: the scene kind <c>vehicle</c> puts one of a <c>.slvehicle</c> file in the world,
/// and <see cref="Vehicles"/> drives, seats, dents and rights them. It knows no key, no player and no person's wishes: a kit's input,
/// a state tree and a cutscene drive through the same calls. Pattern: Plugin.
/// </summary>
public sealed class VehiclesExtension : GameModule
{
    /// <summary>Where the content build puts the extension's vehicles.</summary>
    public const string Folder = "Extensions/Vehicles/";

    public const string SmallCar = Folder + "SmallCar" + VehicleFile.Extension;
    public const string Van = Folder + "Van" + VehicleFile.Extension;
    public const string Truck = Folder + "Truck" + VehicleFile.Extension;
    public const string Motorcycle = Folder + "Motorcycle" + VehicleFile.Extension;
    public const string Trailer = Folder + "Trailer" + VehicleFile.Extension;
    public const string MotorBoat = Folder + "MotorBoat" + VehicleFile.Extension;
    public const string RowingBoat = Folder + "RowingBoat" + VehicleFile.Extension;

    private VehicleLibrary? _library;
    private VehicleTable? _vehicles;

    public override string Name
    {
        get
        {
            return "Vehicles";
        }
    }

    /// <summary>The vehicles of the loaded scenes, once loaded.</summary>
    public VehicleTable Vehicles
    {
        get
        {
            return _vehicles!;
        }
    }

    /// <summary>The vehicle files, once loaded.</summary>
    public VehicleLibrary Library
    {
        get
        {
            return _library!;
        }
    }

    public override void Load(Game game)
    {
        _library = new VehicleLibrary(game.Engine.Resources, game.Engine.Log.Category("Vehicles"));
        _vehicles = new VehicleTable(game, _library);
        VehicleKind kind = new VehicleKind(_vehicles, _library, game.Names);
        game.Components.Register(kind);
        game.Saves.Register(new VehicleSection(game, _vehicles));
        VehicleRules rules = new VehicleRules(_vehicles, game.Names);
        rules.Register(game.Rules);
        VehicleDriveSystem drive = new VehicleDriveSystem(game, _vehicles);
        game.Frame.Add(FramePhaseType.Logic, drive, 20);
        VehicleStateSystem state = new VehicleStateSystem(game, _vehicles);
        game.Frame.Add(FramePhaseType.Simulated, state, 0);
        VehiclePresentationSystem presentation = new VehiclePresentationSystem(_vehicles);
        game.Frame.Add(FramePhaseType.Presentation, presentation, 0);
    }

    /// <summary>Reads a vehicle's file and tells what would drive badly.</summary>
    public override bool Check(Game game, string path)
    {
        if (!path.EndsWith(VehicleFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        VehicleFile? file = _library!.Find(path);
        if (file is not null)
        {
            List<VehicleFault> faults = new List<VehicleFault>();
            VehicleCheck.Find(file, game.Engine.Resources, faults);
            for (int i = 0; i < faults.Count; i++)
            {
                _library.Warn(path + ": " + faults[i].Text);
            }
        }

        return true;
    }

    public override void Unload(Game game)
    {
        if (_vehicles is not null)
        {
            _vehicles.Clear();
        }

        if (_library is not null)
        {
            _library.Dispose();
        }
    }
}
