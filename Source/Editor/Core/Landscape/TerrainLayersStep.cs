using System;

using Straylight.Editor.Core.Undo;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Editor.Core.Landscape;

/// <summary>A change of the ground's layers: their names, surfaces and mean colours, or one more of them.</summary>
public sealed class TerrainLayersStep : UndoStep
{
    private readonly TerrainDocument _document;
    private readonly TerrainLayer[] _before;
    private TerrainLayer[] _after;

    public TerrainLayersStep(string name, TerrainDocument document, ReadOnlySpan<TerrainLayer> before, ReadOnlySpan<TerrainLayer> after)
        : base(name)
    {
        _document = document;
        _before = before.ToArray();
        _after = after.ToArray();
    }

    public override bool IsShown
    {
        get { return true; }
    }

    public override bool ShowsItself
    {
        get { return true; }
    }

    /// <summary>A colour dragged through many is one change.</summary>
    public override bool TryMerge(UndoStep next)
    {
        TerrainLayersStep? other = next as TerrainLayersStep;
        if (other is null || other._document != _document || other.Name != Name || other._after.Length != _after.Length)
        {
            return false;
        }

        _after = other._after;
        return true;
    }

    public override void Undo()
    {
        Set(_before);
    }

    public override void Redo()
    {
        Set(_after);
    }

    private void Set(TerrainLayer[] layers)
    {
        TerrainTable? table = _document.Table;
        if (table is not null)
        {
            table.SetLayers(layers);
        }
    }
}
