using System.Numerics;

using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.BlendSpaces;

/// <summary>
/// Builds a blend space from its file: finds the clips, places the examples (measuring from each clip's root motion where the
/// file gives no place), copies an example at the back of a direction axis to its other end, joins the examples into faces, and
/// works out the weights at every point of a grid over the axes.
/// </summary>
internal sealed class BlendSpaceBuilder(string path, BlendSpaceFile file, IAnimationAssets assets)
{
    /// <summary>Degrees from the back within which a direction counts as the back, standing at both ends of its axis.</summary>
    private const float BackTolerance = 5;

    private readonly List<Clip> _clips = [];
    private readonly List<string> _clipPaths = [];
    private readonly List<int> _exampleClips = [];
    private readonly List<float[]> _positions = [];
    private BlendSpaceAxis[] _axes = [];
    private float[] _minimum = [];
    private float[] _extent = [];
    private Vector3[] _places = [];

    public BlendSpace Build()
    {
        CheckAxes();
        PlaceExamples();
        if (file.Faces is null)
        {
            CopyBacks();
        }

        FindRanges();
        CheckPlaces();
        int[] faces = file.Faces is null ? MakeFaces() : CheckFaces(file.Faces);
        float[][] lines = MakeLines();
        (int[] gridExamples, float[] gridWeights) = MakeGrid(faces, lines);
        float[] positions = [.. _positions.SelectMany(static position => position)];
        return new BlendSpace(path, _axes, [.. _clips], [.. _exampleClips], positions, faces, _minimum, _extent, lines, gridExamples, gridWeights);
    }

    private void CheckAxes()
    {
        int count = file.Axes.Count;
        if (count == 0)
        {
            throw Error("has no axes; a blend space takes one to three.");
        }

        if (count > BlendSpace.MostAxes)
        {
            throw Error($"has {count} axes; a blend space takes one to three.");
        }

        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (BlendSpaceAxis axis in file.Axes)
        {
            if (string.IsNullOrEmpty(axis.Name))
            {
                throw Error("has an axis without a name.");
            }

            if (!names.Add(axis.Name))
            {
                throw Error($"names the axis {axis.Name} twice.");
            }
        }

        _axes = [.. file.Axes.Select(static axis => new BlendSpaceAxis { Name = axis.Name, Measure = axis.Measure })];
        if (file.Examples.Count == 0)
        {
            throw Error("has no examples.");
        }

        if (file.Examples.Count > BlendSpace.MostExamples)
        {
            throw Error($"has {file.Examples.Count} examples; a blend space takes at most {BlendSpace.MostExamples}.");
        }
    }

    private void PlaceExamples()
    {
        foreach (BlendSpaceExample example in file.Examples)
        {
            int clipIndex = FindClip(example.Clip);
            Clip clip = _clips[clipIndex];
            if (example.Position.Count > _axes.Length)
            {
                throw Error($"places {example.Clip} on {example.Position.Count} axes; it has {_axes.Length}.");
            }

            float[] position = new float[_axes.Length];
            for (int axis = 0; axis < _axes.Length; axis++)
            {
                float? given = axis < example.Position.Count ? example.Position[axis] : null;
                float place = given ?? Measure(clip, _axes[axis], example.Clip);
                if (_axes[axis].Measure == BlendSpaceMeasure.Direction)
                {
                    place = PlaceDirection(place);
                }

                position[axis] = place;
            }

            _exampleClips.Add(clipIndex);
            _positions.Add(position);
        }
    }

    private int FindClip(string clipPath)
    {
        int index = _clipPaths.IndexOf(clipPath);
        if (index >= 0)
        {
            return index;
        }

        Clip clip = assets.FindClip(clipPath) ?? throw Error($"plays {clipPath}, which can't be found.");
        _clips.Add(clip);
        _clipPaths.Add(clipPath);
        return _clips.Count - 1;
    }

    private float Measure(Clip clip, BlendSpaceAxis axis, string clipPath)
    {
        switch (axis.Measure)
        {
            case BlendSpaceMeasure.Speed:
                return clip.Speed;
            case BlendSpaceMeasure.Direction:
                return MeasureDirection(clip);
            case BlendSpaceMeasure.Turn:
                return float.RadiansToDegrees(clip.TurnRate);
            case BlendSpaceMeasure.Slope:
                return clip.Slope;
            default:
                throw Error($"gives {clipPath} no place on the axis {axis.Name}, which measures nothing.");
        }
    }

    /// <summary>The degrees from straight ahead the clip's root travels over the clip, in its own space at the start; 0 for a clip that stays.</summary>
    private static float MeasureDirection(Clip clip)
    {
        JointTransform travel = clip.GetRootMotion(0, clip.Duration, 0);
        Vector3 moved = travel.Translation;
        if ((moved.X * moved.X) + (moved.Z * moved.Z) < 1e-8f)
        {
            return 0;
        }

        float radians = MathF.Atan2(moved.X, moved.Z);
        return float.RadiansToDegrees(radians);
    }

    /// <summary>A direction wrapped to between -180 and 180 degrees, one within <see cref="BackTolerance"/> of the back put at it.</summary>
    private static float PlaceDirection(float degrees)
    {
        float place = degrees;
        if (place < -180 || place > 180)
        {
            place = BlendSpace.WrapDirection(place);
        }

        if (MathF.Abs(place) >= 180 - BackTolerance)
        {
            return MathF.CopySign(180, place);
        }

        return place;
    }

    /// <summary>Copies each example at the back of a direction axis to its other end, unless an example stands there already.</summary>
    private void CopyBacks()
    {
        for (int axis = 0; axis < _axes.Length; axis++)
        {
            if (_axes[axis].Measure != BlendSpaceMeasure.Direction)
            {
                continue;
            }

            int count = _positions.Count;
            for (int example = 0; example < count; example++)
            {
                float place = _positions[example][axis];
                if (MathF.Abs(place) < 180)
                {
                    continue;
                }

                float[] copy = [.. _positions[example]];
                copy[axis] = -place;
                if (!_positions.Exists(other => other.AsSpan().SequenceEqual(copy)))
                {
                    _exampleClips.Add(_exampleClips[example]);
                    _positions.Add(copy);
                }
            }
        }
    }

    private void FindRanges()
    {
        _minimum = new float[_axes.Length];
        _extent = new float[_axes.Length];
        for (int axis = 0; axis < _axes.Length; axis++)
        {
            float lowest = float.MaxValue;
            float highest = float.MinValue;
            foreach (float[] position in _positions)
            {
                lowest = MathF.Min(lowest, position[axis]);
                highest = MathF.Max(highest, position[axis]);
            }

            float extent = highest - lowest;
            float magnitude = MathF.Abs(highest);
            float scale = MathF.Max(1, magnitude);
            if (extent <= 1e-6f * scale)
            {
                throw Error($"puts every example at the same place on the axis {_axes[axis].Name}.");
            }

            _minimum[axis] = lowest;
            _extent[axis] = extent;
        }

        _places = new Vector3[_positions.Count];
        Span<float> place = stackalloc float[BlendSpace.MostAxes];
        for (int example = 0; example < _places.Length; example++)
        {
            for (int axis = 0; axis < _axes.Length; axis++)
            {
                place[axis] = (_positions[example][axis] - _minimum[axis]) / _extent[axis];
            }

            _places[example] = new Vector3(place[0], place[1], place[2]);
        }
    }

    private void CheckPlaces()
    {
        for (int first = 0; first < _places.Length; first++)
        {
            for (int second = first + 1; second < _places.Length; second++)
            {
                if (Vector3.DistanceSquared(_places[first], _places[second]) < 1e-12f)
                {
                    string firstClip = _clipPaths[_exampleClips[first]];
                    string secondClip = _clipPaths[_exampleClips[second]];
                    throw Error($"puts {firstClip} and {secondClip} at the same place.");
                }
            }
        }
    }

    /// <summary>Joins the examples: in order along one axis, Delaunay's triangles across two and tetrahedra through three.</summary>
    private int[] MakeFaces()
    {
        switch (_axes.Length)
        {
            case 1:
                return MakeSegments();
            case 2:
                {
                    Vector2[] points = [.. _places.Select(static place => new Vector2(place.X, place.Y))];
                    int[] triangles = Delaunay.Triangulate(points);
                    if (triangles.Length == 0)
                    {
                        throw Error("puts its examples on one line; a blend space of two axes needs them around an area.");
                    }

                    return triangles;
                }

            default:
                {
                    int[] tetrahedra = Delaunay.Tetrahedralize(_places);
                    if (tetrahedra.Length == 0)
                    {
                        throw Error("puts its examples in one plane; a blend space of three axes needs them around a volume.");
                    }

                    return tetrahedra;
                }
        }
    }

    private int[] MakeSegments()
    {
        int[] order = [.. Enumerable.Range(0, _places.Length).OrderBy(example => _places[example].X)];
        int[] segments = new int[(order.Length - 1) * 2];
        for (int segment = 0; segment < order.Length - 1; segment++)
        {
            segments[segment * 2] = order[segment];
            segments[(segment * 2) + 1] = order[segment + 1];
        }

        return segments;
    }

    private int[] CheckFaces(List<int[]> faces)
    {
        int corners = _axes.Length + 1;
        List<int> checkedFaces = [];
        Span<Vector3> points = stackalloc Vector3[BlendSpace.MostAxes + 1];
        foreach (int[] face in faces)
        {
            if (face.Length != corners)
            {
                throw Error($"has a face of {face.Length} examples; a blend space of {_axes.Length} axes takes faces of {corners}.");
            }

            for (int corner = 0; corner < corners; corner++)
            {
                int example = face[corner];
                if (example < 0 || example >= _places.Length)
                {
                    throw Error($"has a face with the example {example}; its examples are 0 to {_places.Length - 1}.");
                }

                points[corner] = _places[example];
            }

            double size = Simplex.Size(points[..corners], _axes.Length);
            if (Math.Abs(size) < 1e-12)
            {
                string named = string.Join(", ", face);
                throw Error($"has a flat face, of the examples {named}.");
            }

            checkedFaces.AddRange(face);
        }

        return [.. checkedFaces];
    }

    /// <summary>
    /// The grid's lines on each axis, from 0 to 1: one at every example's place, and between them as many as keep the lines no
    /// further apart than a 64th of the axis for one axis, a 24th for two and a 10th for three.
    /// </summary>
    private float[][] MakeLines()
    {
        int parts;
        switch (_axes.Length)
        {
            case 1:
                parts = 64;
                break;
            case 2:
                parts = 24;
                break;
            default:
                parts = 10;
                break;
        }

        float[][] lines = new float[_axes.Length][];
        for (int axis = 0; axis < _axes.Length; axis++)
        {
            List<float> places = [.. _places.Select(place => Component(place, axis)).Order()];
            List<float> axisLines = [places[0]];
            foreach (float place in places)
            {
                float last = axisLines[^1];
                float gap = place - last;
                if (gap <= 1e-6f)
                {
                    continue;
                }

                int steps = (int)MathF.Ceiling((gap * parts) - 1e-4f);
                for (int step = 1; step < steps; step++)
                {
                    axisLines.Add(last + (gap * step / steps));
                }

                axisLines.Add(place);
            }

            lines[axis] = [.. axisLines];
        }

        return lines;
    }

    /// <summary>Every grid point's weights, as many entries as a face has corners: the face around the point's, or the nearest place on the faces' edges'.</summary>
    private (int[] Examples, float[] Weights) MakeGrid(int[] faces, float[][] lines)
    {
        int axes = _axes.Length;
        int corners = axes + 1;
        int[] facets = FindFacets(faces, corners);
        int pointCount = 1;
        foreach (float[] axisLines in lines)
        {
            pointCount *= axisLines.Length;
        }

        int[] examples = new int[pointCount * corners];
        float[] weights = new float[pointCount * corners];
        Span<int> line = stackalloc int[BlendSpace.MostAxes];
        Span<double> found = stackalloc double[BlendSpace.MostAxes + 1];
        Span<float> coordinates = stackalloc float[BlendSpace.MostAxes];
        for (int index = 0; index < pointCount; index++)
        {
            int rest = index;
            for (int axis = 0; axis < axes; axis++)
            {
                line[axis] = rest % lines[axis].Length;
                rest /= lines[axis].Length;
                coordinates[axis] = lines[axis][line[axis]];
            }

            Vector3 point = new(coordinates[0], coordinates[1], coordinates[2]);
            Span<int> pointExamples = examples.AsSpan(index * corners, corners);
            Span<float> pointWeights = weights.AsSpan(index * corners, corners);
            if (!WeighInside(faces, corners, point, found, pointExamples))
            {
                WeighNearest(facets, axes, point, found, pointExamples);
            }

            for (int corner = 0; corner < corners; corner++)
            {
                pointWeights[corner] = (float)found[corner];
            }
        }

        return (examples, weights);
    }

    /// <summary>The weights of the first face around the point, those just outside it held at its edge; false when no face holds it.</summary>
    private bool WeighInside(int[] faces, int corners, Vector3 point, Span<double> weights, Span<int> examples)
    {
        Span<Vector3> points = stackalloc Vector3[BlendSpace.MostAxes + 1];
        for (int start = 0; start < faces.Length; start += corners)
        {
            for (int corner = 0; corner < corners; corner++)
            {
                points[corner] = _places[faces[start + corner]];
            }

            if (!Simplex.Weigh(points[..corners], corners - 1, point, weights))
            {
                continue;
            }

            double lowest = 0;
            for (int corner = 0; corner < corners; corner++)
            {
                lowest = Math.Min(lowest, weights[corner]);
            }

            if (lowest < -1e-6)
            {
                continue;
            }

            double sum = 0;
            for (int corner = 0; corner < corners; corner++)
            {
                weights[corner] = Math.Max(0, weights[corner]);
                sum += weights[corner];
            }

            for (int corner = 0; corner < corners; corner++)
            {
                weights[corner] /= sum;
                examples[corner] = faces[start + corner];
            }

            return true;
        }

        return false;
    }

    /// <summary>The weights at the nearest place on the facets on the faces' edges, the facets having a corner fewer than a face.</summary>
    private void WeighNearest(int[] facets, int axes, Vector3 point, Span<double> weights, Span<int> examples)
    {
        Span<Vector3> points = stackalloc Vector3[BlendSpace.MostAxes];
        Span<double> facetWeights = stackalloc double[BlendSpace.MostAxes];
        double nearest = double.MaxValue;
        weights.Clear();
        examples.Clear();
        for (int start = 0; start < facets.Length; start += axes)
        {
            for (int corner = 0; corner < axes; corner++)
            {
                points[corner] = _places[facets[start + corner]];
            }

            double distance = Simplex.Nearest(points[..axes], axes, point, facetWeights);
            if (distance >= nearest)
            {
                continue;
            }

            nearest = distance;
            for (int corner = 0; corner < axes; corner++)
            {
                weights[corner] = facetWeights[corner];
                examples[corner] = facets[start + corner];
            }

            weights[axes] = 0;
            examples[axes] = facets[start];
        }
    }

    /// <summary>The facets of the faces that only one face has, those on the edge of the examples, a corner fewer than a face each.</summary>
    private static int[] FindFacets(int[] faces, int corners)
    {
        Dictionary<(int, int, int), int> uses = [];
        Dictionary<(int, int, int), int[]> found = [];
        for (int start = 0; start < faces.Length; start += corners)
        {
            for (int left = 0; left < corners; left++)
            {
                int[] facet = new int[corners - 1];
                int at = 0;
                for (int corner = 0; corner < corners; corner++)
                {
                    if (corner != left)
                    {
                        facet[at++] = faces[start + corner];
                    }
                }

                int[] sorted = [.. facet.Order()];
                (int, int, int) key = (sorted[0], sorted.Length > 1 ? sorted[1] : -1, sorted.Length > 2 ? sorted[2] : -1);
                uses[key] = uses.GetValueOrDefault(key) + 1;
                found.TryAdd(key, facet);
            }
        }

        List<int> facets = [];
        foreach (((int, int, int) key, int count) in uses)
        {
            if (count == 1)
            {
                facets.AddRange(found[key]);
            }
        }

        return [.. facets];
    }

    private static float Component(Vector3 place, int axis)
    {
        switch (axis)
        {
            case 0:
                return place.X;
            case 1:
                return place.Y;
            default:
                return place.Z;
        }
    }

    private InvalidDataException Error(string message) => new($"{path} {message}");
}
