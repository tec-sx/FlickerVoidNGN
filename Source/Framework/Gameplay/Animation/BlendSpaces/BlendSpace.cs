using System;
using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// A built blend space: clips placed on one to three axes, joined into segments, triangles or tetrahedra, and the examples'
/// weights worked out ahead on a grid over the axes' ranges, its lines at every example's place and between, so a point's weights
/// are a few grid corners mixed. Inside the examples the weights place the point among them; outside, they are the nearest place
/// on their edges'. Its clips keep in step by time, by phase markers or not at all (<see cref="BlendSpaceSync"/>). Shared by every
/// body; <see cref="BlendSpaceBinding"/> plays it on one.
/// </summary>
public sealed class BlendSpace
{
    public const int MostAxes = 3;

    public const int MostExamples = 64;

    /// <summary>The seconds after which an unsynced blend space's time starts again, all its clips looping.</summary>
    public const float UnsyncedTurn = 3600;

    private readonly BlendSpaceAxis[] _axes;
    private readonly Clip[] _clips;
    private readonly float[] _clipRates;
    private readonly float[]?[] _markers;
    private readonly int[] _exampleClips;
    private readonly float[] _positions;
    private readonly int[] _faces;
    private readonly float[] _minimum;
    private readonly float[] _extent;
    private readonly float[] _exampleMinimum;
    private readonly float[] _exampleMaximum;
    private readonly float[][] _lines;
    private readonly int[] _gridExamples;
    private readonly float[] _gridWeights;

    internal BlendSpace(string path, BlendSpaceParts parts)
    {
        Path = path;
        _axes = parts.Axes;
        _clips = parts.Clips;
        _clipRates = parts.ClipRates;
        _markers = parts.Markers;
        _exampleClips = parts.ExampleClips;
        _positions = parts.Positions;
        _faces = parts.Faces;
        _minimum = parts.Minimum;
        _extent = parts.Extent;
        _exampleMinimum = parts.ExampleMinimum;
        _exampleMaximum = parts.ExampleMaximum;
        _lines = parts.Lines;
        _gridExamples = parts.GridExamples;
        _gridWeights = parts.GridWeights;
        Sync = parts.Sync;
        RootMotion = parts.RootMotion;
        SpeedAxis = -1;
        for (int axis = 0; axis < _axes.Length; axis++)
        {
            if (_axes[axis].Measure == BlendSpaceMeasure.Speed)
            {
                SpeedAxis = axis;
                break;
            }
        }

        Loop = true;
        foreach (Clip clip in _clips)
        {
            Loop &= clip.Loop;
        }
    }

    /// <summary>The content path the blend space was built from.</summary>
    public readonly string Path;

    public IReadOnlyList<BlendSpaceAxis> Axes => _axes;

    /// <summary>The clips the examples play, each once for each rate it plays at, in the order the file first names them.</summary>
    public IReadOnlyList<Clip> Clips => _clips;

    /// <summary>The file's examples in its order, then the copies of examples at the back of a direction axis at its other end.</summary>
    public int ExampleCount
    {
        get
        {
            return _exampleClips.Length;
        }
    }

    /// <summary>The examples joined: one more example per face than the axes, segments along one, triangles across two, tetrahedra through three.</summary>
    public IReadOnlyList<int> Faces => _faces;

    /// <summary>Whether every clip loops, so a play of the blend space loops too unless told otherwise.</summary>
    public readonly bool Loop;

    public readonly BlendSpaceSync Sync;

    /// <summary>What every clip's root motion does, in place of its own; null where each clip's own holds.</summary>
    public readonly RootMotionMode? RootMotion;

    /// <summary>The first axis measuring speed, -1 for none: beyond its examples the blend space plays faster or slower.</summary>
    internal readonly int SpeedAxis;

    /// <summary>
    /// The blend space of the file, its clips found in the assets and their phases by the way of the kinds the file names; throws
    /// <see cref="InvalidDataException"/> saying what is wrong with it.
    /// </summary>
    public static BlendSpace Build(string path, BlendSpaceFile file, IAnimationAssets assets, AnimationTypes types)
    {
        BlendSpaceBuilder builder = new BlendSpaceBuilder(path, file, assets, types);
        return builder.Build();
    }

    /// <summary>The divisions of each axis a grid has by default: 64 for one axis, 24 for two and 10 for three.</summary>
    public static int GetDefaultGrid(int axes)
    {
        switch (axes)
        {
            case 1:
                return 64;
            case 2:
                return 24;
            default:
                return 10;
        }
    }

    /// <summary>Whether any of its clips scales a joint away from its rest.</summary>
    public bool ScalesJoints()
    {
        foreach (Clip clip in _clips)
        {
            if (clip.ScalesJoints())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The index in <see cref="Clips"/> of the example's clip.</summary>
    public int GetClipIndex(int example)
    {
        return _exampleClips[example];
    }

    /// <summary>The rate the clip plays at, which its examples give.</summary>
    public float GetClipRate(int clip)
    {
        return _clipRates[clip];
    }

    /// <summary>Whether the clip keeps in step by its phase markers.</summary>
    public bool HasMarkers(int clip)
    {
        return _markers[clip] is not null;
    }

    /// <summary>The example's place on the axis, in the axis's units.</summary>
    public float GetPosition(int example, int axis)
    {
        return _positions[(example * _axes.Length) + axis];
    }

    /// <summary>The lowest value of the axis's range.</summary>
    public float GetMinimum(int axis)
    {
        return _minimum[axis];
    }

    /// <summary>The highest value of the axis's range.</summary>
    public float GetMaximum(int axis)
    {
        return _minimum[axis] + _extent[axis];
    }

    /// <summary>The lowest place of an example on the axis.</summary>
    public float GetExampleMinimum(int axis)
    {
        return _exampleMinimum[axis];
    }

    /// <summary>The highest place of an example on the axis.</summary>
    public float GetExampleMaximum(int axis)
    {
        return _exampleMaximum[axis];
    }

    /// <summary>The weight grid's lines on the axis, in its units.</summary>
    public float[] GetGridLines(int axis)
    {
        float[] lines = _lines[axis];
        float[] values = new float[lines.Length];
        for (int line = 0; line < lines.Length; line++)
        {
            values[line] = _minimum[axis] + (lines[line] * _extent[axis]);
        }

        return values;
    }

    /// <summary>
    /// The clip's time at the phase: the phase's share of its length for <see cref="BlendSpaceSync.Time"/>, the same share of the
    /// way through its phase markers for <see cref="BlendSpaceSync.Phase"/>, and for <see cref="BlendSpaceSync.None"/>, whose phase
    /// is seconds, the seconds at its rate, looping round its length.
    /// </summary>
    public float GetTime(int clip, float phase)
    {
        float duration = _clips[clip].Duration;
        float unwrapped = GetUnwrappedTime(clip, phase);
        if (_markers[clip] is null && (Sync != BlendSpaceSync.None || !Loop))
        {
            return Math.Min(unwrapped, duration);
        }

        return Wrap(unwrapped, duration);
    }

    /// <summary>The phase at which the clip is at the time, within its first turn: the opposite of <see cref="GetTime"/>.</summary>
    public float GetPhase(int clip, float time)
    {
        float duration = _clips[clip].Duration;
        if (duration <= 0)
        {
            return 0;
        }

        if (Sync == BlendSpaceSync.None)
        {
            return time / _clipRates[clip];
        }

        float[]? markers = _markers[clip];
        if (markers is null)
        {
            return time / duration;
        }

        float place = time;
        if (place < markers[0])
        {
            place += duration;
        }

        int segments = markers.Length - 1;
        for (int segment = 0; segment < segments; segment++)
        {
            float start = markers[segment];
            float end = markers[segment + 1];
            if (place < end || segment == segments - 1)
            {
                float within = (place - start) / (end - start);
                return (segment + Math.Clamp(within, 0, 1)) / segments;
            }
        }

        return 0;
    }

    /// <summary>
    /// The clip's time at the phase counted on from its first turn, so it rises with the phase: past its length where its first
    /// phase marker is late in it or an unsynced play has looped.
    /// </summary>
    internal float GetUnwrappedTime(int clip, float phase)
    {
        if (Sync == BlendSpaceSync.None)
        {
            return phase * _clipRates[clip];
        }

        float[]? markers = _markers[clip];
        if (markers is null)
        {
            return phase * _clips[clip].Duration;
        }

        int segments = markers.Length - 1;
        float place = phase * segments;
        int segment = Math.Clamp((int)MathF.Floor(place), 0, segments - 1);
        float within = place - segment;
        return markers[segment] + (within * (markers[segment + 1] - markers[segment]));
    }

    /// <summary>How far the clip's unwrapped time goes on when its phase comes round once.</summary>
    internal float GetTurn(int clip)
    {
        if (Sync == BlendSpaceSync.None)
        {
            return UnsyncedTurn * _clipRates[clip];
        }

        return _clips[clip].Duration;
    }

    /// <summary>
    /// Writes each example's weight at the point, a value per axis in its units, into <paramref name="weights"/>, one per
    /// example; they sum to 1. A direction wraps round at the back, and a point beyond the axes' ranges is held to them.
    /// </summary>
    public void Weigh(ReadOnlySpan<float> point, Span<float> weights)
    {
        weights.Slice(0, _exampleClips.Length).Clear();
        int axes = _axes.Length;
        Span<int> cells = stackalloc int[MostAxes];
        Span<float> amounts = stackalloc float[MostAxes];
        for (int axis = 0; axis < axes; axis++)
        {
            float value = axis < point.Length ? point[axis] : 0;
            float place = Normalise(axis, value);
            float[] lines = _lines[axis];
            int cell = FindCell(lines, place);
            float width = lines[cell + 1] - lines[cell];
            cells[axis] = cell;
            amounts[axis] = Math.Clamp((place - lines[cell]) / width, 0, 1);
        }

        int entries = axes + 1;
        int corners = 1 << axes;
        for (int corner = 0; corner < corners; corner++)
        {
            float share = 1;
            int index = 0;
            int stride = 1;
            for (int axis = 0; axis < axes; axis++)
            {
                bool upper = (corner & (1 << axis)) != 0;
                share *= upper ? amounts[axis] : 1 - amounts[axis];
                index += (cells[axis] + (upper ? 1 : 0)) * stride;
                stride *= _lines[axis].Length;
            }

            if (share <= 0)
            {
                continue;
            }

            int start = index * entries;
            for (int entry = 0; entry < entries; entry++)
            {
                float weight = _gridWeights[start + entry];
                if (weight > 0)
                {
                    weights[_gridExamples[start + entry]] += weight * share;
                }
            }
        }
    }

    /// <summary>A direction wrapped to between -180 and 180 degrees.</summary>
    internal static float WrapDirection(float degrees)
    {
        float turned = (degrees + 180) % 360;
        if (turned < 0)
        {
            turned += 360;
        }

        return turned - 180;
    }

    /// <summary>The value's place in the axis's range, from 0 to 1.</summary>
    private float Normalise(int axis, float value)
    {
        if (_axes[axis].Measure == BlendSpaceMeasure.Direction && (value < -180 || value > 180))
        {
            value = WrapDirection(value);
        }

        float place = (value - _minimum[axis]) / _extent[axis];
        return Math.Clamp(place, 0, 1);
    }

    private static float Wrap(float time, float duration)
    {
        if (duration <= 0)
        {
            return 0;
        }

        float wrapped = time % duration;
        if (wrapped < 0)
        {
            wrapped += duration;
        }

        return wrapped;
    }

    /// <summary>The cell of the grid lines the place falls in: the last line at or below it, short of the last line.</summary>
    private static int FindCell(float[] lines, float place)
    {
        int low = 0;
        int high = lines.Length - 2;
        while (low < high)
        {
            int middle = (low + high + 1) >> 1;
            if (lines[middle] <= place)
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
}
