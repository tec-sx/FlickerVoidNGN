using System;
using Straylight.Framework.Presentation.Graphics.Views;

namespace Straylight.Framework.Presentation.Graphics;

/// <summary>For one kind of a render scene's rows, in each layer, the table row each scene row is written from.</summary>
internal sealed class RowOwners
{
    private readonly int[][] _owners = new int[RenderLayers.Count][];

    public RowOwners()
    {
        for (int layer = 0; layer < RenderLayers.Count; layer++)
        {
            _owners[layer] = Array.Empty<int>();
        }
    }

    public int Get(int layer, int sceneRow)
    {
        return _owners[layer][sceneRow];
    }

    public void Set(int layer, int sceneRow, int owner)
    {
        int[] owners = _owners[layer];
        if (sceneRow >= owners.Length)
        {
            owners = Grow(layer, sceneRow);
        }

        owners[sceneRow] = owner;
    }

    private int[] Grow(int layer, int sceneRow)
    {
        int size = Math.Max(16, _owners[layer].Length * 2);
        while (size <= sceneRow)
        {
            size *= 2;
        }

        Array.Resize(ref _owners[layer], size);
        return _owners[layer];
    }
}
