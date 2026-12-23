using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Water;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Game;

/// <summary>Finds the water a ray from the camera meets, as water has neither a body nor a box of its own to pick.</summary>
internal static class WaterPicker
{
    private const int Steps = 128;

    // A ray along the surface still comes down through the box in some steps of this slope.
    private const float LeastFall = 0.05f;

    /// <summary>The nearest surface before the distance, which becomes the one it is met at.</summary>
    public static bool TryPick(WaterTable waters, in Ray ray, ref float distance, out Entity water)
    {
        water = Entity.None;
        for (int row = 0; row < waters.Count; row++)
        {
            Bounds box = waters.GetBounds(row);
            float enter;
            if (!ray.IntersectBox(box.Min, box.Max, out enter))
            {
                continue;
            }

            Entity body = waters.GetEntity(row);
            float fall = MathF.Max(MathF.Abs(ray.Direction.Y), LeastFall);
            float step = (box.Max.Y - box.Min.Y) / (fall * Steps);
            for (int i = 0; i <= Steps; i++)
            {
                float along = enter + (i * step);
                if (along >= distance)
                {
                    break;
                }

                Vector3 point = ray.GetPoint(along);
                WaterSample sample;
                if (waters.TrySample(point, out sample) && sample.Body == body && point.Y <= sample.Height && point.Y > sample.Height - sample.Depth)
                {
                    distance = along;
                    water = body;
                    break;
                }
            }
        }

        return !water.IsNone;
    }
}
