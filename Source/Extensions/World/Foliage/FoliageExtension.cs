using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Extensions.Foliage.Rules;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage;

/// <summary>
/// The plants of a level, as a Framework extension a game lists among its modules: trees, bushes, grass, reeds and ivy grown from
/// <c>.slfoliage</c> files, set one by one or by rule, drawn in batches that sway in the mood's wind, walked into, felled and
/// asked for through its table. It stands on the Terrain extension's ground and keeps to the Water extension's shores when a game lists
/// those before it. Pattern: Plugin.
/// </summary>
public sealed class FoliageExtension : GameModule
{
    /// <summary>The plants' place among the systems of Logic, after the ground and the water.</summary>
    public const int Order = 20;

    private FoliageTable? _plants;
    private PlantLibrary? _library;
    private FoliageSystem? _system;
    private FoliageSystem? _loads;

    public override string Name
    {
        get
        {
            return "Foliage";
        }
    }

    /// <summary>Every plant of the loaded scenes, once the extension is loaded.</summary>
    public FoliageTable Plants
    {
        get
        {
            return _plants!;
        }
    }

    /// <summary>What an editor paints plants with.</summary>
    public FieldBrush Brush { get; private set; } = null!;

    /// <summary>What happened to plants this frame.</summary>
    public EventList<FoliageEvent> Events { get; private set; } = null!;

    /// <summary>The grown plants, by the paths of their files.</summary>
    public PlantLibrary Library
    {
        get
        {
            return _library!;
        }
    }

    public override void Load(Game game)
    {
        LogCategory log = game.Engine.Log.Category(Name);
        TerrainExtension? terrain;
        game.Modules.TryGet(out terrain);
        TerrainTable? ground = null;
        if (terrain is not null)
        {
            ground = terrain.Table;
        }

        WaterExtension? water;
        game.Modules.TryGet(out water);
        WaterTable? waters = null;
        if (water is not null)
        {
            waters = water.Waters;
        }

        Events = game.Events.Declare<FoliageEvent>(this);
        _library = new PlantLibrary(game.Engine.Graphics, game.Engine.Resources, game.Tags, log);
        _plants = new FoliageTable(game, _library, ground, waters, Events, log);
        Brush = new FieldBrush(_plants);
        game.Components.Register(new FoliageKind(_plants));
        game.Components.Register(new FoliageScatterKind(_plants));
        game.Components.Register(new FoliageFieldKind(_plants, game.Engine.Resources));
        game.Saves.Register(new FoliageSection(game, _plants));
        FoliageRules rules = new FoliageRules(game, _plants);
        rules.Register(game.Rules);
        _system = new FoliageSystem(_plants, false);
        _loads = new FoliageSystem(_plants, true);
        game.Frame.Add(FramePhaseType.Logic, _system, Order);
        game.Frame.Add(FramePhaseType.Settled, _loads, Order);
    }

    public override bool Check(Game game, string path)
    {
        if (!Path.GetExtension(path).Equals(PlantFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        List<string> problems = new List<string>();
        PlantLibrary.Check(game.Engine.Resources, path, problems);
        LogCategory log = game.Engine.Log.Category(Name);
        for (int i = 0; i < problems.Count; i++)
        {
            log.Write(LogLevel.Warning, problems[i]);
        }

        return true;
    }

    public override void Unload(Game game)
    {
        if (_system is not null && _loads is not null)
        {
            game.Frame.Remove(_system);
            game.Frame.Remove(_loads);
        }

        _library?.Dispose();
    }
}
