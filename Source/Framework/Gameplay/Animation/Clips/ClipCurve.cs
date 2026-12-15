using System;
using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// A named value of a clip, written into the pose's channel of the same name: one value per frame, or, reduced, values at the
/// frames kept, in order, the frames between them on the line from one to the next.
/// </summary>
public sealed class ClipCurve
{
    public readonly string Name;

    public readonly float[] Values;

    public ClipCurve(string name, float[] values)
    {
        Name = name;
        Values = values;
    }

    /// <summary>The frames <see cref="Values"/> are at, first and last included; empty when there is a value for every frame.</summary>
    public int[] Frames = Array.Empty<int>();

    /// <summary>The bytes the curve's values and kept frames take.</summary>
    public int Size
    {
        get
        {
            return (Values.Length + Frames.Length) * sizeof(float);
        }
    }

    /// <summary>The value at the frame, on the line between the kept frames around it.</summary>
    public float ValueAt(int frame)
    {
        if (Frames.Length == 0)
        {
            return Values[frame];
        }

        int found = Array.BinarySearch(Frames, frame);
        if (found >= 0)
        {
            return Values[found];
        }

        int after = ~found;
        if (after >= Frames.Length)
        {
            return Values[Values.Length - 1];
        }

        if (after == 0)
        {
            return Values[0];
        }

        int before = after - 1;
        float amount = (float)(frame - Frames[before]) / (Frames[after] - Frames[before]);
        return Values[before] + ((Values[after] - Values[before]) * amount);
    }

    /// <summary>
    /// The curve with only the frames the line from one kept frame to the next holds within <paramref name="tolerance"/>, or the
    /// curve as it is when keeping frames would take more bytes than its values do.
    /// </summary>
    public ClipCurve Reduce(float tolerance)
    {
        if (Frames.Length > 0 || Values.Length < 3)
        {
            return this;
        }

        List<int> kept = new List<int>();
        kept.Add(0);
        int start = 0;
        int last = Values.Length - 1;
        while (start < last)
        {
            int end = start + 1;
            while (end < last && Holds(start, end + 1, tolerance))
            {
                end++;
            }

            kept.Add(end);
            start = end;
        }

        if (kept.Count * 2 >= Values.Length)
        {
            return this;
        }

        float[] values = new float[kept.Count];
        for (int index = 0; index < values.Length; index++)
        {
            values[index] = Values[kept[index]];
        }

        ClipCurve reduced = new ClipCurve(Name, values);
        reduced.Frames = kept.ToArray();
        return reduced;
    }

    /// <summary>Whether every frame between the two lies within the tolerance of the line between their values.</summary>
    private bool Holds(int start, int end, float tolerance)
    {
        float from = Values[start];
        float to = Values[end];
        for (int frame = start + 1; frame < end; frame++)
        {
            float amount = (float)(frame - start) / (end - start);
            float line = from + ((to - from) * amount);
            if (MathF.Abs(Values[frame] - line) > tolerance)
            {
                return false;
            }
        }

        return true;
    }
}
