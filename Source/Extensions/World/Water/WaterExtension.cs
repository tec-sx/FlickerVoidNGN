using System;
using System.Collections.Generic;
using System.IO;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Water.Floats;
using Straylight.Extensions.Water.Looks;
using Straylight.Extensions.Water.Wading;
using Straylight.Framework;

namespace Straylight.Extensions.Water;

/// <summary>
/// Rivers, lakes and the sea, as a Framework extension a game lists among its modules: bodies of water a scene lays out (the kind
/// <c>water</c>), drawn, flowing, asked about and floated on through its tables. With the Terrain extension it cuts their beds into the
/// ground; without it they lie over what still bodies there are. Pattern: Plugin.
/// </summary>
public sealed class WaterExtension : GameModule
{
    private const int BeforeTerrain = TerrainExtension.Order - 1;
    private const int AfterTerrain = TerrainExtension.Order + 1;

    private readonly List<GameSystem> _systems = new List<GameSystem>();
    private WaterLookLibrary? _looks;
    private WaterTable? _waters;
    private FloatTable? _floats;
    private WadeTable? _wades;
    private RippleList? _ripples;

    public override string Name
    {
        get
        {
            return "Water";
        }
    }

    /// <summary>The bodies of water, once the extension is loaded.</summary>
    public WaterTable Waters
    {
        get
        {
            return _waters!;
        }
    }

    /// <summary>The bodies that float.</summary>
    public FloatTable Floats
    {
        get
        {
            return _floats!;
        }
    }

    /// <summary>The movers that wade and swim.</summary>
    public WadeTable Wades
    {
        get
        {
            return _wades!;
        }
    }

    /// <summary>Touches of the water: whoever throws a stone in rings it here.</summary>
    public RippleList Ripples
    {
        get
        {
            return _ripples!;
        }
    }

    public WaterLookLibrary Looks
    {
        get
        {
            return _looks!;
        }
    }

    public override void Load(Game game)
    {
        _looks = new WaterLookLibrary(game.Engine.Resources, game.Engine.Log.Category(Name));
        _waters = new WaterTable(game, _looks);
        _ripples = new RippleList(game);
        _floats = new FloatTable(game, _waters, _ripples, _waters.Sounds);
        _wades = new WadeTable(game, _waters, _ripples, _waters.Sounds);
        game.Components.Register(new WaterKind(_waters));
        game.Components.Register(new FloatsKind(_floats, game.Physics));
        game.Components.Register(new WadesKind(_wades, game.Navigation.Movers));
        Add(game, FramePhaseType.Logic, WaterStepType.Follow, BeforeTerrain);
        Add(game, FramePhaseType.Logic, WaterStepType.Bake, AfterTerrain);
        Add(game, FramePhaseType.Logic, WaterStepType.Float, AfterTerrain + 1);
        Add(game, FramePhaseType.Simulated, WaterStepType.Wade, 0);
        Add(game, FramePhaseType.Presentation, WaterStepType.Present, 0);
        Add(game, FramePhaseType.Settled, WaterStepType.Follow, BeforeTerrain);
        Add(game, FramePhaseType.Settled, WaterStepType.BakeLoaded, AfterTerrain);
    }

    public override void Start(Game game)
    {
        TerrainExtension? terrain;
        game.Modules.TryGet(out terrain);
        Waters.Start(terrain);
    }

    public override bool Check(Game game, string path)
    {
        if (!Path.GetExtension(path).Equals(WaterLook.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        Looks.Find(path);
        return true;
    }

    public override void Unload(Game game)
    {
        for (int i = 0; i < _systems.Count; i++)
        {
            game.Frame.Remove(_systems[i]);
        }

        _systems.Clear();
        _waters?.Dispose();
        _looks?.Dispose();
    }

    private void Add(Game game, FramePhaseType phase, WaterStepType step, int order)
    {
        GameSystem system = new WaterSystem(_waters!, _floats!, _wades!, step);
        _systems.Add(system);
        game.Frame.Add(phase, system, order);
    }
}
