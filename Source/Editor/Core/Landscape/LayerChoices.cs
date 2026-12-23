using System;
using System.Collections.Generic;

using Straylight.Extensions.Terrain;

namespace Straylight.Editor.Core.Landscape;

/// <summary>The ground's layers to choose one from, after None, with the one in use at the end where the ground has none of its name.</summary>
public sealed class LayerChoices
{
    private List<string> _names = new List<string>();

    /// <summary>The names; the list stays the same object while they do, or the field that shows it would forget its choice.</summary>
    public IReadOnlyList<string> Find(TerrainTable? table, string used)
    {
        List<string> names = new List<string>();
        names.Add("None");
        if (table is not null)
        {
            names.AddRange(table.LayerNames);
        }

        if (used.Length > 0 && !names.Contains(used))
        {
            names.Add(used);
        }

        if (names.Count != _names.Count || !IsStart(names, _names))
        {
            _names = names;
        }

        return _names;
    }

    /// <summary>The number of the layer in the list, 0 for none.</summary>
    public static int IndexOf(IReadOnlyList<string> names, string layer)
    {
        for (int i = 1; i < names.Count; i++)
        {
            if (string.Equals(names[i], layer, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return 0;
    }

    private static bool IsStart(List<string> names, List<string> others)
    {
        for (int i = 0; i < names.Count; i++)
        {
            if (!string.Equals(names[i], others[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
