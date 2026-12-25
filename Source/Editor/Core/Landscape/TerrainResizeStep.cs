using System.Collections.Generic;

using Straylight.Editor.Core.Undo;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>A ground made larger or smaller by whole tiles, holding what a trim cuts away.</summary>
public sealed class TerrainResizeStep : UndoStep
{
    private readonly TerrainDocument _document;
    private readonly List<TerrainTileEdit> _cut = new List<TerrainTileEdit>();
    private readonly int _oldX;
    private readonly int _oldZ;
    private readonly int _newX;
    private readonly int _newZ;
    private readonly int _shiftX;
    private readonly int _shiftZ;

    public TerrainResizeStep(TerrainDocument document, TerrainTable table, int tilesX, int tilesZ, int shiftX, int shiftZ)
        : base("Resize ground")
    {
        _document = document;
        _oldX = table.Head.TilesX;
        _oldZ = table.Head.TilesZ;
        _newX = tilesX;
        _newZ = tilesZ;
        _shiftX = shiftX;
        _shiftZ = shiftZ;
        for (int tile = 0; tile < _oldX * _oldZ; tile++)
        {
            int tileX = tile % _oldX;
            int tileZ = tile / _oldX;
            bool stays = tileX + shiftX >= 0 && tileX + shiftX < tilesX && tileZ + shiftZ >= 0 && tileZ + shiftZ < tilesZ;
            for (TerrainDataType data = TerrainDataType.Heights; !stays && data <= TerrainDataType.Cells; data++)
            {
                _cut.Add(new TerrainTileEdit(table, tileX, tileZ, data));
            }
        }
    }

    public override long Size
    {
        get
        {
            long size = 0;
            for (int i = 0; i < _cut.Count; i++)
            {
                size += _cut[i].Before.Length;
            }

            return size;
        }
    }

    public override void Undo()
    {
        TerrainTable? table = _document.Table;
        if (table is null)
        {
            return;
        }

        table.Resize(_oldX, _oldZ, -_shiftX, -_shiftZ);
        for (int i = 0; i < _cut.Count; i++)
        {
            TerrainTileEdit edit = _cut[i];
            table.PasteTile(edit.TileX, edit.TileZ, edit.Data, edit.Before);
        }

        _document.DropOutside(_newX, _newZ, _oldX, _oldZ);
    }

    public override void Redo()
    {
        TerrainTable? table = _document.Table;
        if (table is not null)
        {
            table.Resize(_newX, _newZ, _shiftX, _shiftZ);
            _document.DropOutside(_oldX, _oldZ, _newX, _newZ);
        }
    }
}
