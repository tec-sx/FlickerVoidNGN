using System.Collections.Generic;
using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>A curve of straight lines between keys, each at an input above the one before, held at its ends.</summary>
public static class KeyedCurve
{
    public static float Evaluate(IReadOnlyList<Vector2> keys, float input)
    {
        if (keys.Count == 0)
        {
            return input;
        }

        if (input <= keys[0].X)
        {
            return keys[0].Y;
        }

        for (int key = 1; key < keys.Count; key++)
        {
            Vector2 next = keys[key];
            if (input <= next.X)
            {
                Vector2 previous = keys[key - 1];
                float amount = (input - previous.X) / (next.X - previous.X);
                return previous.Y + ((next.Y - previous.Y) * amount);
            }
        }

        return keys[keys.Count - 1].Y;
    }
}
