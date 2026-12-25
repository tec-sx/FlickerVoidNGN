using System;
using System.Collections.Generic;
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

    /// <summary>Keeps the layers whose bounds hold ground; edges given the wrong way round are turned, and both are told.</summary>
    public override void OnLoaded(DefinitionLibrary library)
    {
        List<MapLayer> good = new List<MapLayer>();
        for (int i = 0; i < Layers.Length; i++)
        {
            MapLayer layer = Layers[i];
            float[] bounds = layer.Bounds;
            if (!layer.HasBounds())
            {
                library.Tell(this, "the layer '" + layer.Name + "' is left out, as its bounds are not a west, north, east and south edge with ground between.");
                continue;
            }

            if (bounds[0] > bounds[2] || bounds[1] > bounds[3])
            {
                layer.Bounds = new float[] { MathF.Min(bounds[0], bounds[2]), MathF.Min(bounds[1], bounds[3]), MathF.Max(bounds[0], bounds[2]), MathF.Max(bounds[1], bounds[3]) };
                library.Tell(this, "the bounds of the layer '" + layer.Name + "' are given the wrong way round (west, north, east, south) and are turned.");
            }

            good.Add(layer);
        }

        Layers = good.ToArray();
    }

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
