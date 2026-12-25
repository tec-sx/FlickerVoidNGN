using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// A stroke in hand: it keeps each tile a brush is about to touch as it was, and the ground's bodies and paths wait until it ends, when
/// the tiles that changed become one undo step.
/// </summary>
public sealed class TerrainStroke
{
    private List<TerrainTileEdit> _edits = new List<TerrainTileEdit>();
    private TerrainDocument? _document;
    private string _name = string.Empty;

    public bool IsOpen
    {
        get { return _document is not null; }
    }

    public void Begin(TerrainDocument document, string name)
    {
        TerrainTable? table = document.Table;
        if (table is null)
        {
            return;
        }

        _document = document;
        _name = name;
        _edits.Clear();
        table.HoldsBodies = true;
    }

    /// <summary>Keeps the tiles under a square, half so wide as told, about a place, before a brush writes the data there.</summary>
    public void Touch(Vector2 centre, float reach, TerrainDataType data)
    {
        TerrainTable? table = FindTable();
        if (table is null)
        {
            return;
        }

        table.Focus = new Vector3(centre.X, table.Origin.Y, centre.Y);
        float tile = table.Cell * TerrainDocument.TileCells;
        // A sample on the edge two tiles share is in both.
        float beside = reach + table.Cell;
        int firstX = Find(centre.X - beside - table.Origin.X, tile, table.Head.TilesX);
        int lastX = Find(centre.X + beside - table.Origin.X, tile, table.Head.TilesX);
        int firstZ = Find(centre.Y - beside - table.Origin.Z, tile, table.Head.TilesZ);
        int lastZ = Find(centre.Y + beside - table.Origin.Z, tile, table.Head.TilesZ);
        for (int tileZ = firstZ; tileZ <= lastZ; tileZ++)
        {
            for (int tileX = firstX; tileX <= lastX; tileX++)
            {
                if (!Holds(tileX, tileZ, data))
                {
                    TerrainTileEdit edit = new TerrainTileEdit(table, tileX, tileZ, data);
                    _edits.Add(edit);
                }
            }
        }
    }

    /// <summary>Ends the stroke as one undo step; one that changed nothing leaves none.</summary>
    public void End()
    {
        TerrainTable? table = FindTable();
        TerrainDocument? document = _document;
        _document = null;
        if (table is null || document is null)
        {
            return;
        }

        List<TerrainTileEdit> changed = new List<TerrainTileEdit>();
        for (int i = 0; i < _edits.Count; i++)
        {
            if (_edits[i].End(table))
            {
                changed.Add(_edits[i]);
            }
        }

        _edits = new List<TerrainTileEdit>();
        table.HoldsBodies = false;
        if (changed.Count > 0)
        {
            TerrainStep step = new TerrainStep(_name, document, changed);
            document.Record(step);
        }

        document.Lay();
    }

    /// <summary>Puts the ground back as it was and records nothing.</summary>
    public void Cancel()
    {
        TerrainTable? table = FindTable();
        _document = null;
        if (table is null)
        {
            return;
        }

        for (int i = 0; i < _edits.Count; i++)
        {
            TerrainTileEdit edit = _edits[i];
            table.PasteTile(edit.TileX, edit.TileZ, edit.Data, edit.Before);
        }

        _edits.Clear();
        table.HoldsBodies = false;
    }

    private TerrainTable? FindTable()
    {
        if (_document is null)
        {
            return null;
        }

        return _document.Table;
    }

    private bool Holds(int tileX, int tileZ, TerrainDataType data)
    {
        for (int i = 0; i < _edits.Count; i++)
        {
            if (_edits[i].TileX == tileX && _edits[i].TileZ == tileZ && _edits[i].Data == data)
            {
                return true;
            }
        }

        return false;
    }

    private static int Find(float along, float tile, int tiles)
    {
        int found = (int)MathF.Floor(along / tile);
        return Math.Clamp(found, 0, tiles - 1);
    }
}
