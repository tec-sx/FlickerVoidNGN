using System;

namespace Straylight.Framework.Curves;

/// <summary>
/// A value over time through keys, each saying how the curve leaves it: smooth keys make a cubic whose slopes are held back so it
/// never passes a neighbouring key (flat at a peak or a dip), linear keys go straight, constant keys hold, and free keys give their
/// own slopes. Without a period the ends hold; with one (24 for the hours of a day) the last key leads round to the first. Keys are
/// sorted by time once, and the later of two at one time wins. Read by many, never changed. Pattern: Value Object.
/// </summary>
public sealed class Curve
{
    public static readonly Curve Empty = new Curve(ReadOnlySpan<CurveKey>.Empty, 0);

    private const float MinSpan = 1e-6f;

    /// <summary>Keeps a smooth slope from passing a neighbour's value (Fritsch and Carlson's bound for a monotone cubic).</summary>
    private const float SlopeLimit = 3;

    /// <summary>Above zero, the curve repeats every this many units of time.</summary>
    public readonly float Period;

    private readonly float[] _times;
    private readonly float[] _values;
    private readonly CurveKeyType[] _types;
    private readonly float[] _ins;
    private readonly float[] _outs;

    public Curve(ReadOnlySpan<CurveKey> keys, float period)
    {
        CurveKey[] sorted = keys.ToArray();
        for (int i = 1; i < sorted.Length; i++)
        {
            CurveKey key = sorted[i];
            int j = i - 1;
            while (j >= 0 && sorted[j].Time > key.Time)
            {
                sorted[j + 1] = sorted[j];
                j--;
            }

            sorted[j + 1] = key;
        }

        int count = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            bool sharedWithNext = i + 1 < sorted.Length && sorted[i + 1].Time == sorted[i].Time;
            if (!sharedWithNext)
            {
                sorted[count] = sorted[i];
                count++;
            }
        }

        _times = new float[count];
        _values = new float[count];
        _types = new CurveKeyType[count];
        _ins = new float[count];
        _outs = new float[count];
        for (int i = 0; i < count; i++)
        {
            _times[i] = sorted[i].Time;
            _values[i] = sorted[i].Value;
            _types[i] = sorted[i].Type;
            _ins[i] = sorted[i].In;
            _outs[i] = sorted[i].Out;
        }

        Period = 0;
        if (period > 0)
        {
            Period = period;
        }
    }

    public int Count
    {
        get
        {
            return _times.Length;
        }
    }

    /// <summary>The first key's time; 0 with none.</summary>
    public float Start
    {
        get
        {
            if (_times.Length == 0)
            {
                return 0;
            }

            return _times[0];
        }
    }

    /// <summary>The last key's time; 0 with none.</summary>
    public float End
    {
        get
        {
            if (_times.Length == 0)
            {
                return 0;
            }

            return _times[_times.Length - 1];
        }
    }

    public CurveKey GetKey(int index)
    {
        CurveKey key = new CurveKey(_times[index], _values[index], _types[index]);
        key.In = _ins[index];
        key.Out = _outs[index];
        return key;
    }

    public float Evaluate(float time)
    {
        int count = _times.Length;
        if (count == 0)
        {
            return 0;
        }

        if (count == 1)
        {
            return _values[0];
        }

        if (Period > 0)
        {
            return EvaluateWrapped(time);
        }

        int last = count - 1;
        if (time <= _times[0])
        {
            return _values[0];
        }

        if (time >= _times[last])
        {
            return _values[last];
        }

        Place place = new Place();
        place.Time = time;
        place.From = FindLastAtOrBefore(time);
        place.FromTime = _times[place.From];
        place.To = place.From + 1;
        place.ToTime = _times[place.To];
        place.Before = place.From - 1;
        if (place.Before >= 0)
        {
            place.BeforeTime = _times[place.Before];
        }

        place.After = place.To + 1;
        if (place.After <= last)
        {
            place.AfterTime = _times[place.After];
        }
        else
        {
            place.After = -1;
        }

        return Blend(in place);
    }

    private float EvaluateWrapped(float time)
    {
        float period = Period;
        int last = _times.Length - 1;
        float turns = MathF.Floor(time / period);
        float wrapped = time - (turns * period);
        if (wrapped >= period)
        {
            wrapped = 0;
        }

        Place place = new Place();
        place.Time = wrapped;
        float fromShift = -period;
        place.From = last;
        if (wrapped >= _times[0])
        {
            place.From = FindLastAtOrBefore(wrapped);
            fromShift = 0;
        }

        float toShift = 0;
        place.To = place.From + 1;
        if (place.From == last)
        {
            place.To = 0;
            toShift = fromShift + period;
        }

        float beforeShift = fromShift;
        place.Before = place.From - 1;
        if (place.From == 0)
        {
            place.Before = last;
            beforeShift = -period;
        }

        float afterShift = toShift;
        place.After = place.To + 1;
        if (place.To == last)
        {
            place.After = 0;
            afterShift = toShift + period;
        }

        place.FromTime = _times[place.From] + fromShift;
        place.ToTime = _times[place.To] + toShift;
        place.BeforeTime = _times[place.Before] + beforeShift;
        place.AfterTime = _times[place.After] + afterShift;
        return Blend(in place);
    }

    /// <summary>The value at a place between two keys; the keys before and after shape the smooth slopes when there are any.</summary>
    private float Blend(in Place place)
    {
        float fromValue = _values[place.From];
        float toValue = _values[place.To];
        CurveKeyType fromType = _types[place.From];
        float span = place.ToTime - place.FromTime;
        if (fromType == CurveKeyType.Constant || span < MinSpan)
        {
            return fromValue;
        }

        float along = (place.Time - place.FromTime) / span;
        if (fromType == CurveKeyType.Linear)
        {
            return fromValue + ((toValue - fromValue) * along);
        }

        float chord = (toValue - fromValue) / span;
        float leave = _outs[place.From];
        if (fromType == CurveKeyType.Smooth)
        {
            float into = float.NaN;
            float beforeValue = 0;
            if (place.Before >= 0)
            {
                beforeValue = _values[place.Before];
                into = Slope(place.BeforeTime, beforeValue, place.FromTime, fromValue);
            }

            leave = Smooth(into, chord, place.ToTime - place.BeforeTime, toValue - beforeValue);
        }

        float arrive = chord;
        CurveKeyType toType = _types[place.To];
        if (toType == CurveKeyType.Free)
        {
            arrive = _ins[place.To];
        }
        else if (toType == CurveKeyType.Smooth)
        {
            float outOf = float.NaN;
            float afterValue = 0;
            if (place.After >= 0)
            {
                afterValue = _values[place.After];
                outOf = Slope(place.ToTime, toValue, place.AfterTime, afterValue);
            }

            arrive = Smooth(chord, outOf, place.AfterTime - place.FromTime, afterValue - fromValue);
        }

        return Hermite(fromValue, leave * span, toValue, arrive * span, along);
    }

    private int FindLastAtOrBefore(float time)
    {
        int low = 0;
        int high = _times.Length - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (_times[middle] <= time)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    /// <summary>The slope between two keys, or none (NaN) when they share a time.</summary>
    private static float Slope(float fromTime, float fromValue, float toTime, float toValue)
    {
        float span = toTime - fromTime;
        if (span < MinSpan)
        {
            return float.NaN;
        }

        return (toValue - fromValue) / span;
    }

    /// <summary>
    /// The slope through a smooth key from the slopes into and out of it: the one it has at an end, flat at a peak or a dip, and
    /// otherwise the slope between its neighbours, held back so the curve never passes them.
    /// </summary>
    private static float Smooth(float into, float outOf, float neighbourSpan, float neighbourRise)
    {
        if (float.IsNaN(into))
        {
            if (float.IsNaN(outOf))
            {
                return 0;
            }

            return outOf;
        }

        if (float.IsNaN(outOf))
        {
            return into;
        }

        if (into * outOf <= 0)
        {
            return 0;
        }

        float through = neighbourRise / neighbourSpan;
        float gentlest = MathF.Min(MathF.Abs(into), MathF.Abs(outOf));
        float held = MathF.Min(MathF.Abs(through), SlopeLimit * gentlest);
        return MathF.CopySign(held, through);
    }

    private static float Hermite(float from, float leave, float to, float arrive, float along)
    {
        float squared = along * along;
        float cubed = squared * along;
        float fromWeight = (2 * cubed) - (3 * squared) + 1;
        float leaveWeight = cubed - (2 * squared) + along;
        float toWeight = (3 * squared) - (2 * cubed);
        float arriveWeight = cubed - squared;
        return (from * fromWeight) + (leave * leaveWeight) + (to * toWeight) + (arrive * arriveWeight);
    }

    /// <summary>Where a time falls: the keys it lies between and their neighbours (-1 for none), with their times, shifted when wrapped.</summary>
    private struct Place
    {
        public float Time;
        public int Before;
        public float BeforeTime;
        public int From;
        public float FromTime;
        public int To;
        public float ToTime;
        public int After;
        public float AfterTime;
    }
}
