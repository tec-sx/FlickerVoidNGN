using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Undo;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>One stroke over the ground: the tiles it changed, as they were before it and after.</summary>
public sealed class TerrainStep : UndoStep
{
    private readonly TerrainDocument _document;
    private readonly List<TerrainTileEdit> _edits;

    public TerrainStep(string name, TerrainDocument document, List<TerrainTileEdit> edits)
        : base(name)
    {
        _document = document;
        _edits = edits;
    }

    public override long Size
    {
        get
        {
            long size = 0;
            for (int i = 0; i < _edits.Count; i++)
            {
                size += _edits[i].Before.Length + _edits[i].After.Length;
            }

            return size;
        }
    }

    public override bool IsShown
    {
        get { return true; }
    }

    public override bool ShowsItself
    {
        get { return true; }
    }

    public override void Undo()
    {
        for (int i = 0; i < _edits.Count; i++)
        {
            TerrainTileEdit edit = _edits[i];
            Paste(edit, edit.Before);
        }
    }

    public override void Redo()
    {
        for (int i = 0; i < _edits.Count; i++)
        {
            TerrainTileEdit edit = _edits[i];
            Paste(edit, edit.After);
        }
    }

    private void Paste(TerrainTileEdit edit, ReadOnlySpan<byte> bytes)
    {
        TerrainTable? table = _document.Table;
        if (table is not null && edit.TileX < table.Head.TilesX && edit.TileZ < table.Head.TilesZ)
        {
            table.PasteTile(edit.TileX, edit.TileZ, edit.Data, bytes);
        }
    }
}
