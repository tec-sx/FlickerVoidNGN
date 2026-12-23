using System;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Driving;

/// <summary>
/// The driving kit, a module a game lists after Vehicles (and after Camera, when it has it): people get into and out of vehicles by
/// walking to them, the player drives the one they sit down in with the keys of the game's input map, and the picture follows. The
/// effects <c>enterVehicle</c> and <c>leaveVehicle</c>, the condition <c>inVehicle</c>.
/// </summary>
public sealed class DrivingKit : GameModule
{
    // Before the vehicles' own system, which is at 20, so a key is driven the frame it goes down.
    private const int SystemOrder = 10;

    private readonly DrivingSetup _setup;
    private VehicleTable? _vehicles;
    private BoardingTable? _boardings;
    private DrivingSystem? _system;
    private EntityNames? _names;

    public DrivingKit()
        : this(new DrivingSetup())
    {
    }

    public DrivingKit(DrivingSetup setup)
    {
        _setup = setup;
    }

    public override string Name
    {
        get
        {
            return "Driving";
        }
    }

    public BoardingTable Boardings
    {
        get
        {
            return _boardings!;
        }
    }

    /// <summary>What the player's dashboard shows this frame.</summary>
    public ref readonly DriveReading Reading
    {
        get
        {
            return ref _system!.Reading;
        }
    }

    /// <summary>The actions of driving with what a player reads beside each key, in the order a menu shows them.</summary>
    public DrivingKey[] GetKeys()
    {
        return new DrivingKey[]
        {
            new DrivingKey(_setup.Move, "Driving.Key.Move", "Drive and steer"),
            new DrivingKey(_setup.Accelerate, "Driving.Key.Accelerate", "Accelerate"),
            new DrivingKey(_setup.Brake, "Driving.Key.Brake", "Brake"),
            new DrivingKey(_setup.HandBrake, "Driving.Key.HandBrake", "Handbrake"),
            new DrivingKey(_setup.Lamps, "Driving.Key.Lamps", "Lights"),
            new DrivingKey(_setup.Horn, "Driving.Key.Horn", "Horn"),
            new DrivingKey(_setup.Trailer, "Driving.Key.Trailer", "Hitch or unhitch"),
            new DrivingKey(_setup.Leave, "Driving.Key.Leave", "Get out"),
        };
    }

    public override void Load(Game game)
    {
        VehiclesExtension? extension;
        if (!game.Modules.TryGet(out extension))
        {
            throw new InvalidOperationException("The Driving kit needs the Vehicles extension listed before it.");
        }

        _vehicles = extension!.Vehicles;
        _names = game.Names;
        _boardings = new BoardingTable(game, _vehicles);
        DriveCamera? picture = null;
        CameraExtension? camera;
        if (_setup.MovesCamera && game.Direction is not null && game.Modules.TryGet(out camera) && camera!.Director is not null)
        {
            picture = new DriveCamera(game, _vehicles, _setup, camera.Director, game.Direction);
        }

        _system = new DrivingSystem(game, _vehicles, _boardings, _setup, picture);
        game.Rules.RegisterEffect(BoardEffect.EnterName, ReadEnter);
        game.Rules.RegisterEffect(BoardEffect.LeaveName, ReadLeave);
        game.Rules.RegisterCondition(InVehicleCondition.Name, ReadInVehicle);
        game.Frame.Add(FramePhaseType.Logic, _system, SystemOrder);
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            _system.End();
            game.Frame.Remove(_system);
        }
    }

    private Effect ReadEnter(FieldReader fields)
    {
        BoardEffect effect = new BoardEffect(_vehicles!, _boardings!, _names!);
        effect.Vehicle = fields.Id("entity"u8);
        effect.Seat = fields.Text("seat"u8, string.Empty);
        effect.Runs = fields.Switch("run"u8, false);
        return effect;
    }

    private Effect ReadLeave(FieldReader fields)
    {
        BoardEffect effect = new BoardEffect(_vehicles!, _boardings!, _names!);
        effect.Leaves = true;
        return effect;
    }

    private Condition ReadInVehicle(FieldReader fields)
    {
        RuleSubjectType on = fields.Subject(RuleSubjectType.Instigator);
        bool driving = fields.Switch("driving"u8, false);
        InVehicleCondition condition = new InVehicleCondition(_vehicles!.Seats, on, driving);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }
}
