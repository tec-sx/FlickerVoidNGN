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
    private TerrainSystem? _system;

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

    public override void Load(Game game)
    {
        _table = new TerrainTable(game);
        game.Components.Register(new TerrainKind(_table));
        _system = new TerrainSystem(_table);
        game.Frame.Add(FramePhaseType.Logic, _system, Order);
    }

    public override bool Check(Game game, string path)
    {
        if (!Path.GetExtension(path).Equals(TerrainHead.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        List<string> problems = new List<string>();
        TerrainFiles.Load(game.Engine.Resources, path, game.Tags, problems);
        LogCategory log = game.Engine.Log.Category(Name);
        for (int i = 0; i < problems.Count; i++)
        {
            log.Write(LogLevel.Warning, problems[i]);
        }

        return true;
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }

        if (_table is not null)
        {
            _table.Dispose();
        }
    }
}
