using Straylight.Extensions.Architect.Elevators;
using Straylight.Extensions.Architect.Seeing;
using Straylight.Framework;

namespace Straylight.Extensions.Architect;

/// <summary>
/// Buildings made from plans kept in the scene, as a Framework extension a game lists: the kind <c>building</c> (a plan of corners,
/// walls, openings and rooms; the floor and the walls are made as solids, open where the plan has openings, and each room is an indoor
/// volume) and the kind <c>fitting</c> (a door's or window's template states the opening it cuts). It knows no door: a fitting's leaf
/// is a solid on a joint, and the game's own logic opens it. Its content is the plain pack of fittings, which the content build puts
/// under <c>Extensions/Architect</c>. Pattern: Plugin.
/// </summary>
public sealed class ArchitectExtension : GameModule
{
    /// <summary>Where the content build puts the extension's content.</summary>
    public const string Folder = "Extensions/Architect/";

    /// <summary>The plain pack: a door, a double door, a sliding door and a window.</summary>
    public const string Fittings = Folder + "Fittings/";

    private BuildingTable? _buildings;
    private FittingKind? _fittings;
    private ArchitectSystem? _system;
    private ElevatorSystem? _elevators;
    private BuildingView? _view;
    private BuildingViewSystem? _seeing;

    public override string Name
    {
        get
        {
            return "Architect";
        }
    }

    /// <summary>The buildings of the loaded scenes, once loaded.</summary>
    public BuildingTable Buildings
    {
        get
        {
            return _buildings!;
        }
    }

    /// <summary>The fittings of the loaded scenes, once loaded.</summary>
    public FittingKind FittingRows
    {
        get
        {
            return _fittings!;
        }
    }

    /// <summary>What opens the building the player is in to the camera, once loaded; the game names its viewer.</summary>
    public BuildingView View
    {
        get
        {
            return _view!;
        }
    }

    public override void Load(Game game)
    {
        _fittings = new FittingKind();
        _buildings = new BuildingTable(game, _fittings);
        game.Components.Register(_fittings);
        BuildingKind kind = new BuildingKind(_buildings);
        game.Components.Register(kind);
        _system = new ArchitectSystem(_buildings);
        game.Frame.Add(FramePhaseType.Logic, _system);
        _elevators = new ElevatorSystem(_buildings.Elevators);
        game.Frame.Add(FramePhaseType.Logic, _elevators);
        game.Saves.Register(new ElevatorSection(game, _buildings.Elevators));
        _view = new BuildingView(game, _buildings);
        _seeing = new BuildingViewSystem(_view);
        game.Frame.Add(FramePhaseType.Settled, _seeing);
        ElevatorRules rules = new ElevatorRules(_buildings, game.Names, game.Transforms);
        rules.Register(game.Rules);
    }

    public override void Start(Game game)
    {
        _buildings!.Ground.Start();
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }

        if (_elevators is not null)
        {
            game.Frame.Remove(_elevators);
        }

        if (_seeing is not null)
        {
            game.Frame.Remove(_seeing);
        }
    }
}
