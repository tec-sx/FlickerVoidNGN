using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework;

namespace Straylight.Extensions.Terrain;

/// <summary>
/// The ground of a level, as a Framework extension a game lists among its modules: one sculpted and painted surface a scene (the kind
/// <c>terrain</c>), drawn, lit and walked on in tiles, which others ask and shape through its table. It knows no water, plant or
/// building; they know it. Pattern: Plugin.
/// </summary>
public sealed class TerrainExtension : GameModule
{
    /// <summary>The ground's place among the systems of Logic, before whatever asks where it changed.</summary>
    public const int Order = -10;

    private TerrainTable? _table;
    private TerrainModifiers? _modifiers;
    private TerrainSystem? _system;
    private TerrainSystem? _loads;

    public override string Name
    {
        get
        {
            return "Terrain";
        }
    }

    /// <summary>The ground, once the extension is loaded.</summary>
    public TerrainTable Table
    {
        get
        {
            return _table!;
        }
    }

    /// <summary>What is laid over the ground without touching it, once the extension is loaded.</summary>
    public TerrainModifiers Modifiers
    {
        get
        {
            return _modifiers!;
        }
    }

    public override void Load(Game game)
    {
        _modifiers = new TerrainModifiers(game);
        _table = new TerrainTable(game, _modifiers);
        TerrainPathKind paths = new TerrainPathKind(game, _table, _modifiers);
        TerrainAreaKind areas = new TerrainAreaKind(game, _table, _modifiers);
        game.Components.Register(new TerrainKind(_table));
        game.Components.Register(paths);
        game.Components.Register(areas);
        _system = new TerrainSystem(_table, paths, areas, false);
        _loads = new TerrainSystem(_table, paths, areas, true);
        game.Frame.Add(FramePhaseType.Logic, _system, Order);
        game.Frame.Add(FramePhaseType.Settled, _loads, Order);
    }

    public override bool Check(Game game, string path)
    {
        if (!Path.GetExtension(path).Equals(TerrainHead.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        List<string> problems = new List<string>();
        TerrainGrid? grid = TerrainFiles.Load(game.Engine.Resources, path, game.Tags, problems);
        if (grid is not null)
        {
            GroundMaterial.Check(game.Engine.Resources, grid.Head, path, problems);
        }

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

        if (_table is not null)
        {
            _table.Dispose();
        }
    }
}
