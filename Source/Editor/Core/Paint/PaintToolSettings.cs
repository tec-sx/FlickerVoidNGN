using System;
using System.Collections.Generic;

using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Paint;

/// <summary>What the brushes of the painted layers have beside the brush: the scene's layers as tiles, those of what is selected first and by their numbers.</summary>
public sealed class PaintToolSettings : PaintPalette
{
    /// <summary>Whose layers have numbers: what is selected, or what wears its paint for it; null with nothing selected.</summary>
    public SceneEntity? Thing { get; private set; }

    public string ThingName
    {
        get { return Thing is null ? string.Empty : Thing.Name; }
    }

    /// <summary>The thing's layers, the topmost first.</summary>
    public IReadOnlyList<CoatLayerRow> Layers { get; private set; } = Array.Empty<CoatLayerRow>();

    public override string PickerName
    {
        get { return "Add"; }
    }

    /// <summary>Takes a layer of what is selected in hand by its number; false when it has no such layer.</summary>
    public bool Choose(int number)
    {
        if (number < 1 || number > Layers.Count)
        {
            return false;
        }

        string material = Layers[Layers.Count - number].Tile.Material;
        if (material.Length == 0)
        {
            return false;
        }

        Material = material;
        return true;
    }

    protected override void Collect(List<PaintTile> tiles)
    {
        SceneEntity? selected = Mode.Scene.Selection.Selected;
        Thing = selected is null ? null : Mode.Coats.FindWearer(selected);
        List<string> own = Thing is null ? new List<string>() : Mode.Coats.GetLayers(Thing);
        List<CoatLayerRow> layers = new List<CoatLayerRow>();
        bool isSame = own.Count == Layers.Count;
        for (int index = own.Count - 1; index >= 0; index--)
        {
            PaintTile tile = FindTile(own[index]);
            isSame = isSame && Layers[layers.Count].Tile == tile;
            layers.Add(new CoatLayerRow(index + 1, tile));
        }

        if (!isSame)
        {
            Layers = layers;
        }

        for (int index = 0; index < own.Count; index++)
        {
            if (own[index].Length > 0)
            {
                Add(tiles, own[index], index + 1);
            }
        }

        List<string> others = Mode.Coats.FindMaterials();
        others.Sort(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < others.Count; index++)
        {
            Add(tiles, others[index], 0);
        }
    }

    protected override TilePicture? Draw(PaintPreview preview, PaintTile tile)
    {
        return preview.DrawLayer(tile.Material);
    }
}
