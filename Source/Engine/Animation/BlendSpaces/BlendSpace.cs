using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Graphs;

namespace FlickerVoid.Engine.Animation.BlendSpaces;

/// <summary>
/// A built blend space: clips placed on one to three axes, joined into segments, triangles or tetrahedra, and the examples'
/// weights worked out ahead on a grid over the axes, its lines at every example's place and between, so a point's weights are
/// a few grid corners mixed. Inside the examples the weights place the point among them; outside, they are the nearest place on
/// their edges'. Shared by every body; <see cref="BlendSpaceBinding"/> plays it on one.
/// </summary>
public sealed class BlendSpace
{
    public const int MostAxes = 3;

    public const int MostExamples = 64;

    private readonly BlendSpaceAxis[] _axes;
    private readonly Clip[] _clips;
    private readonly int[] _exampleClips;
    private readonly float[] _positions;
    private readonly int[] _faces;
    private readonly float[] _minimum;
    private readonly float[] _extent;
    private readonly float[][] _lines;
    private readonly int[] _gridExamples;
    private readonly float[] _gridWeights;

    internal BlendSpace(string path, BlendSpaceAxis[] axes, Clip[] clips, int[] exampleClips, float[] positions, int[] faces, float[] minimum, float[] extent, float[][] lines, int[] gridExamples, float[] gridWeights)
    {
        Path = path;
        _faces = faces;
        _axes = axes;
        _clips = clips;
        _exampleClips = exampleClips;
        _positions = positions;
        _minimum = minimum;
        _extent = extent;
        _lines = lines;
        _gridExamples = gridExamples;
        _gridWeights = gridWeights;
        SpeedAxis = Array.FindIndex(axes, static axis => axis.Measure == BlendSpaceMeasure.Speed);
        Loop = Array.TrueForAll(clips, static clip => clip.Loop);
    }

    /// <summary>The content path the blend space was built from.</summary>
    public string Path { get; }

    public IReadOnlyList<BlendSpaceAxis> Axes => _axes;

    /// <summary>The clips the examples play, each once, in the order the file first names them.</summary>
    public IReadOnlyList<Clip> Clips => _clips;

    /// <summary>The file's examples in its order, then the copies of examples at the back of a direction axis at its other end.</summary>
    public int ExampleCount => _exampleClips.Length;

    /// <summary>The examples joined: one more example per face than the axes, segments along one, triangles across two, tetrahedra through three.</summary>
    public IReadOnlyList<int> Faces => _faces;

    /// <summary>Whether every clip loops, so a play of the blend space loops too unless told otherwise.</summary>
    public bool Loop { get; }

    /// <summary>The first axis measuring speed, -1 for none: beyond its examples the blend space plays faster or slower.</summary>
    internal int SpeedAxis { get; }

    /// <summary>The blend space of the file, its clips found in the assets; throws <see cref="InvalidDataException"/> saying what is wrong with it.</summary>
    public static BlendSpace Build(string path, BlendSpaceFile file, IAnimationAssets assets)
    {
        BlendSpaceBuilder builder = new(path, file, assets);
        return builder.Build();
    }

    /// <summary>Whether any of its clips scales a joint away from its rest.</summary>
    public bool ScalesJoints() => Array.Exists(_clips, static clip => clip.ScalesJoints());

    /// <summary>The index in <see cref="Clips"/> of the example's clip.</summary>
    public int GetClipIndex(int example) => _exampleClips[example];

    /// <summary>The example's place on the axis, in the axis's units.</summary>
    public float GetPosition(int example, int axis) => _positions[(example * _axes.Length) + axis];

    /// <summary>The lowest place of an example on the axis.</summary>
    public float GetMinimum(int axis) => _minimum[axis];

    /// <summary>The highest place of an example on the axis.</summary>
    public float GetMaximum(int axis) => _minimum[axis] + _extent[axis];

    /// <summary>
    /// Writes each example's weight at the point, a value per axis in its units, into <paramref name="weights"/>, one per
    /// example; they sum to 1. A direction wraps round at the back, and a point beyond the examples' places is held to them.
    /// </summary>
    public void Weigh(ReadOnlySpan<float> point, Span<float> weights)
    {
        weights[.._exampleClips.Length].Clear();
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

    /// <summary>The value's place between the examples' lowest and highest on the axis, from 0 to 1.</summary>
    private float Normalise(int axis, float value)
    {
        if (_axes[axis].Measure == BlendSpaceMeasure.Direction && (value < -180 || value > 180))
        {
            value = WrapDirection(value);
        }

        float place = (value - _minimum[axis]) / _extent[axis];
        return Math.Clamp(place, 0, 1);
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
