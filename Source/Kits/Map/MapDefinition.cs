using System;
using System.Numerics;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Map;

/// <summary>
/// A map of an area (<c>"type": "map"</c>): its layers, used while the navigator stands on one of them and its conditions hold (once
/// the player owns it); the higher priority wins where maps overlap, so an interior's map replaces the town's around it.
/// </summary>
public sealed class MapDefinition : Definition
{
    public int Priority;
    public ConditionSet AvailableWhen = ConditionSet.Empty;
    public MapLayer[] Layers = Array.Empty<MapLayer>();

    /// <summary>The layer covering a point, one limited in height before one that is not; -1 when none does.</summary>
    public int FindLayerAt(Vector3 point)
    {
        int fallback = -1;
        for (int i = 0; i < Layers.Length; i++)
        {
            MapLayer layer = Layers[i];
            if (!layer.Contains(point))
            {
                continue;
            }

            if (layer.LimitHeight)
            {
                return i;
            }

            if (fallback < 0)
            {
                fallback = i;
            }
        }

        return fallback;
    }
}
