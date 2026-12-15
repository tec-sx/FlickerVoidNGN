using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// Builds a blend space from its file: finds the clips, places the examples (measuring from each clip's root motion at its rate
/// where the file gives no place), copies an example at the back of a direction axis to its other end, joins the examples into
/// faces, works out the weights at every point of a grid over the axes' ranges, and finds each clip's phase markers.
/// </summary>
internal sealed class BlendSpaceBuilder
{
    private readonly string _path;
    private readonly BlendSpaceFile _file;
    private readonly IAnimationAssets _assets;
    /// <summary>Degrees from the back within which a direction counts as the back, standing at both ends of its axis.</summary>
    private const float BackTolerance = 5;

    private readonly List<Clip> _clips = new List<Clip>();
    private readonly List<string> _clipPaths = new List<string>();
    private readonly List<float> _clipRates = new List<float>();
    private readonly List<int> _exampleClips = new List<int>();
    private readonly List<float[]> _positions = new List<float[]>();
    private BlendSpaceAxis[] _axes = Array.Empty<BlendSpaceAxis>();
    private float[] _minimum = Array.Empty<float>();
    private float[] _extent = Array.Empty<float>();
    private float[] _exampleMinimum = Array.Empty<float>();
    private float[] _exampleMaximum = Array.Empty<float>();
    private Vector3[] _places = Array.Empty<Vector3>();

    public BlendSpace Build()
    {
        CheckAxes();
        PlaceExamples();
        if (_file.Faces is null)
        {
            CopyBacks();
        }

        FindRanges();
        CheckPlaces();
        int[] faces = _file.Faces is null ? MakeFaces() : CheckFaces(_file.Faces);
        float[][] lines = MakeLines();
        int[] gridExamples = MakeGrid(faces, lines, out float[] gridWeights);
        BlendSpaceParts parts = new BlendSpaceParts()
        {
            Axes = _axes,
            Clips = _clips.ToArray(),
            ClipRates = _clipRates.ToArray(),
            Markers = FindMarkers(),
            ExampleClips = _exampleClips.ToArray(),
            Positions = FlattenPositions(),
            Faces = faces,
            Minimum = _minimum,
            Extent = _extent,
            ExampleMinimum = _exampleMinimum,
            ExampleMaximum = _exampleMaximum,
            Lines = lines,
            GridExamples = gridExamples,
            GridWeights = gridWeights,
            Sync = _file.Sync,
            RootMotion = _file.RootMotion,
        };
        return new BlendSpace(_path, parts);
    }

    private void CheckAxes()
    {
        int count = _file.Axes.Count;
        if (count == 0)
        {
            throw Error("has no axes; a blend space takes one to three.");
        }

        if (count > BlendSpace.MostAxes)
        {
            throw Error("has " + count + " axes; a blend space takes one to three.");
        }

        HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
        foreach (BlendSpaceAxis axis in _file.Axes)
        {
            if (string.IsNullOrEmpty(axis.Name))
            {
                throw Error("has an axis without a name.");
            }

            if (!names.Add(axis.Name))
            {
                throw Error("names the axis " + axis.Name + " twice.");
            }
        }

        _axes = new BlendSpaceAxis[count];
        for (int axis = 0; axis < count; axis++)
        {
            BlendSpaceAxis given = _file.Axes[axis];
            BlendSpaceAxis copy = new BlendSpaceAxis();
            copy.Name = given.Name;
            copy.Measure = given.Measure;
            copy.Minimum = given.Minimum;
            copy.Maximum = given.Maximum;
            _axes[axis] = copy;
        }

        if (_file.Grid is not null)
        {
            foreach (int divisions in _file.Grid)
            {
                if (divisions < 1)
                {
                    throw Error("divides an axis of its grid into fewer than one part.");
                }
            }
        }

        if (_file.Examples.Count == 0)
        {
            throw Error("has no examples.");
        }

        if (_file.Examples.Count > BlendSpace.MostExamples)
        {
            throw Error("has " + _file.Examples.Count + " examples; a blend space takes at most " + BlendSpace.MostExamples + ".");
        }
    }

    private void PlaceExamples()
    {
        foreach (BlendSpaceExample example in _file.Examples)
        {
            if (!(example.Rate > 0))
            {
                throw Error("plays " + example.Clip + " at the rate " + example.Rate + "; a rate is above 0.");
            }

            int clipIndex = FindClip(example.Clip, example.Rate);
            Clip clip = _clips[clipIndex];
            if (example.Position.Count > _axes.Length)
            {
                throw Error("places " + example.Clip + " on " + example.Position.Count + " axes; it has " + _axes.Length + ".");
            }

            float[] position = new float[_axes.Length];
            for (int axis = 0; axis < _axes.Length; axis++)
            {
                float? given = axis < example.Position.Count ? example.Position[axis] : null;
                float place = given ?? Measure(clip, example.Rate, _axes[axis], example.Clip);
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

    /// <summary>The clip at the rate, found once for each rate it plays at.</summary>
    private int FindClip(string clipPath, float rate)
    {
        for (int index = 0; index < _clipPaths.Count; index++)
        {
            if (_clipPaths[index] == clipPath && _clipRates[index] == rate)
            {
                return index;
            }
        }

        int known = _clipPaths.IndexOf(clipPath);
        Clip? clip = known >= 0 ? _clips[known] : _assets.FindClip(clipPath);
        if (clip is null)
        {
            throw Error("plays " + clipPath + ", which can't be found.");
        }

        _clips.Add(clip);
        _clipPaths.Add(clipPath);
        _clipRates.Add(rate);
        return _clips.Count - 1;
    }

    private float Measure(Clip clip, float rate, BlendSpaceAxis axis, string clipPath)
    {
        switch (axis.Measure)
        {
            case BlendSpaceMeasure.Speed:
                return clip.Speed * rate;
            case BlendSpaceMeasure.Direction:
                return MeasureDirection(clip);
            case BlendSpaceMeasure.Turn:
                return float.RadiansToDegrees(clip.TurnRate) * rate;
            case BlendSpaceMeasure.Slope:
                return clip.Slope;
            default:
                throw Error("gives " + clipPath + " no place on the axis " + axis.Name + ", which measures nothing.");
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

                float[] copy = (float[])_positions[example].Clone();
                copy[axis] = -place;
                if (!HasPosition(copy))
                {
                    _exampleClips.Add(_exampleClips[example]);
                    _positions.Add(copy);
                }
            }
        }
    }

    /// <summary>Each axis's range: the file's, widened to hold the examples.</summary>
    private void FindRanges()
    {
        _minimum = new float[_axes.Length];
        _extent = new float[_axes.Length];
        _exampleMinimum = new float[_axes.Length];
        _exampleMaximum = new float[_axes.Length];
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
                throw Error("puts every example at the same place on the axis " + _axes[axis].Name + ".");
            }

            _exampleMinimum[axis] = lowest;
            _exampleMaximum[axis] = highest;
            float minimum = MathF.Min(lowest, _axes[axis].Minimum ?? lowest);
            float maximum = MathF.Max(highest, _axes[axis].Maximum ?? highest);
            _minimum[axis] = minimum;
            _extent[axis] = maximum - minimum;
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
                    throw Error("puts " + firstClip + " and " + secondClip + " at the same place.");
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
                    Vector2[] points = new Vector2[_places.Length];
                    for (int example = 0; example < _places.Length; example++)
                    {
                        points[example] = new Vector2(_places[example].X, _places[example].Y);
                    }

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
        int[] order = new int[_places.Length];
        for (int example = 0; example < order.Length; example++)
        {
            int at = example;
            while (at > 0 && _places[order[at - 1]].X > _places[example].X)
            {
                order[at] = order[at - 1];
                at--;
            }

            order[at] = example;
        }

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
        List<int> checkedFaces = new List<int>();
        Span<Vector3> points = stackalloc Vector3[BlendSpace.MostAxes + 1];
        foreach (int[] face in faces)
        {
            if (face.Length != corners)
            {
                throw Error("has a face of " + face.Length + " examples; a blend space of " + _axes.Length + " axes takes faces of " + corners + ".");
            }

            for (int corner = 0; corner < corners; corner++)
            {
                int example = face[corner];
                if (example < 0 || example >= _places.Length)
                {
                    throw Error("has a face with the example " + example + "; its examples are 0 to " + (_places.Length - 1) + ".");
                }

                points[corner] = _places[example];
            }

            double size = Simplex.Size(points.Slice(0, corners), _axes.Length);
            if (Math.Abs(size) < 1e-12)
            {
                string named = string.Join(", ", face);
                throw Error("has a flat face, of the examples " + named + ".");
            }

            checkedFaces.AddRange(face);
        }

        return checkedFaces.ToArray();
    }

    /// <summary>
    /// The grid's lines on each axis, from 0 to 1: one at each end, one at every example's place, and between them as many as keep
    /// the lines no further apart than the file's division of the axis, by default <see cref="BlendSpace.GetDefaultGrid"/>'s.
    /// </summary>
    private float[][] MakeLines()
    {
        int fallback = BlendSpace.GetDefaultGrid(_axes.Length);
        float[][] lines = new float[_axes.Length][];
        for (int axis = 0; axis < _axes.Length; axis++)
        {
            int parts = fallback;
            if (_file.Grid is not null && axis < _file.Grid.Count)
            {
                parts = _file.Grid[axis];
            }

            List<float> places = new List<float>(_places.Length + 2);
            places.Add(0);
            foreach (Vector3 example in _places)
            {
                places.Add(Component(example, axis));
            }

            places.Add(1);
            places.Sort();
            List<float> axisLines = new List<float>();
            axisLines.Add(places[0]);
            foreach (float place in places)
            {
                float last = axisLines[axisLines.Count - 1];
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

            lines[axis] = axisLines.ToArray();
        }

        return lines;
    }

    /// <summary>Every grid point's weights, as many entries as a face has corners: the face around the point's, or the nearest place on the faces' edges'.</summary>
    private int[] MakeGrid(int[] faces, float[][] lines, out float[] weights)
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
        weights = new float[pointCount * corners];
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

            Vector3 point = new Vector3(coordinates[0], coordinates[1], coordinates[2]);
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

        return examples;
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

            if (!Simplex.Weigh(points.Slice(0, corners), corners - 1, point, weights))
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

            double distance = Simplex.Nearest(points.Slice(0, axes), axes, point, facetWeights);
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
        Dictionary<long, int> uses = new Dictionary<long, int>();
        Dictionary<long, int[]> found = new Dictionary<long, int[]>();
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

                long key = MakeFacetKey(facet);
                uses[key] = uses.GetValueOrDefault(key) + 1;
                found.TryAdd(key, facet);
            }
        }

        List<int> facets = new List<int>();
        foreach (KeyValuePair<long, int> use in uses)
        {
            if (use.Value == 1)
            {
                facets.AddRange(found[use.Key]);
            }
        }

        return facets.ToArray();
    }

    /// <summary>A facet's examples, least first, packed 21 bits each (an example past the facet's corners is none), so a facet's faces meet on one key.</summary>
    private static long MakeFacetKey(int[] facet)
    {
        Span<long> sorted = stackalloc long[BlendSpace.MostAxes];
        sorted.Fill(0);
        for (int corner = 0; corner < facet.Length; corner++)
        {
            long value = facet[corner] + 1;
            int at = corner;
            while (at > 0 && sorted[at - 1] > value)
            {
                sorted[at] = sorted[at - 1];
                at--;
            }

            sorted[at] = value;
        }

        return (sorted[0] << 42) | (sorted[1] << 21) | sorted[2];
    }

    private float[] FlattenPositions()
    {
        int axes = _axes.Length;
        float[] positions = new float[_positions.Count * axes];
        for (int example = 0; example < _positions.Count; example++)
        {
            Array.Copy(_positions[example], 0, positions, example * axes, axes);
        }

        return positions;
    }

    private bool HasPosition(float[] position)
    {
        foreach (float[] other in _positions)
        {
            if (other.AsSpan().SequenceEqual(position))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Each clip's phase markers when the blend space keeps in step by phase and every clip loops; null for a clip with none.</summary>
    private float[]?[] FindMarkers()
    {
        float[]?[] markers = new float[]?[_clips.Count];
        if (_file.Sync != BlendSpaceSync.Phase)
        {
            return markers;
        }

        foreach (Clip clip in _clips)
        {
            if (!clip.Loop)
            {
                return markers;
            }
        }

        Dictionary<Clip, float[]?> found = new Dictionary<Clip, float[]?>();
        for (int clip = 0; clip < _clips.Count; clip++)
        {
            if (!found.TryGetValue(_clips[clip], out float[]? clipMarkers))
            {
                clipMarkers = MakeMarkers(_clips[clip]);
                found[_clips[clip]] = clipMarkers;
            }

            markers[clip] = clipMarkers;
        }

        KeepCommonMarkers(markers);
        return markers;
    }

    /// <summary>
    /// Leaves the markers only of the clips with as many as most clips have (the fewer on a tie), so a phase falls on the same
    /// plant in each; the others keep in step by time, as a clip without markers does.
    /// </summary>
    private static void KeepCommonMarkers(float[]?[] markers)
    {
        Dictionary<int, int> counts = new Dictionary<int, int>();
        foreach (float[]? clipMarkers in markers)
        {
            if (clipMarkers is not null)
            {
                counts[clipMarkers.Length] = counts.GetValueOrDefault(clipMarkers.Length) + 1;
            }
        }

        int common = 0;
        int most = 0;
        foreach (KeyValuePair<int, int> count in counts)
        {
            int length = count.Key;
            int clips = count.Value;
            if (clips > most || (clips == most && length < common))
            {
                common = length;
                most = clips;
            }
        }

        for (int clip = 0; clip < markers.Length; clip++)
        {
            float[]? clipMarkers = markers[clip];
            if (clipMarkers is not null && clipMarkers.Length != common)
            {
                markers[clip] = null;
            }
        }
    }

    /// <summary>
    /// The clip's phase markers in its seconds: its foot plants' starts (not one at its start that goes on from its end) or its
    /// events named starting with the file's phases, in time order from the one of the least name, those after it put a length
    /// on, ending with the first a length on; null when it has none.
    /// </summary>
    private float[]? MakeMarkers(Clip clip)
    {
        List<PhaseMarker> found = new List<PhaseMarker>();
        if (_file.Phases == BlendSpaceFile.Footsteps)
        {
            AddFootsteps(clip, found);
        }
        else
        {
            foreach (ClipEvent clipEvent in clip.Events)
            {
                if (clipEvent.Name.StartsWith(_file.Phases, StringComparison.Ordinal))
                {
                    float time = Math.Clamp(clipEvent.Time, 0, clip.Duration);
                    found.Add(new PhaseMarker(clipEvent.Name, time));
                }
            }
        }

        found.Sort(PhaseMarker.Compare);
        for (int marker = found.Count - 1; marker >= 0; marker--)
        {
            if (found[marker].Time >= clip.Duration)
            {
                found.RemoveAt(marker);
            }
        }

        for (int marker = found.Count - 1; marker > 0; marker--)
        {
            if (found[marker].Time - found[marker - 1].Time < 1e-5f)
            {
                found.RemoveAt(marker);
            }
        }

        if (found.Count == 0 || clip.Duration <= 0)
        {
            return null;
        }

        int first = 0;
        for (int marker = 1; marker < found.Count; marker++)
        {
            if (string.CompareOrdinal(found[marker].Name, found[first].Name) < 0)
            {
                first = marker;
            }
        }

        float[] markers = new float[found.Count + 1];
        for (int marker = 0; marker < found.Count; marker++)
        {
            int at = (first + marker) % found.Count;
            float time = found[at].Time;
            if (at < first)
            {
                time += clip.Duration;
            }

            markers[marker] = time;
        }

        markers[markers.Length - 1] = markers[0] + clip.Duration;
        return markers;
    }

    private static void AddFootsteps(Clip clip, List<PhaseMarker> found)
    {
        IReadOnlyList<ClipFootstep> steps = ClipFootsteps.Measure(clip);
        double nearEnd = clip.Duration - (0.5 / clip.FrameRate);
        foreach (ClipFootstep step in steps)
        {
            bool goesOn = false;
            if (step.Start <= 0)
            {
                for (int other = 0; other < steps.Count; other++)
                {
                    ClipFootstep otherStep = steps[other];
                    bool same = otherStep.Side == step.Side && otherStep.Start == step.Start && otherStep.End == step.End;
                    goesOn |= !same && otherStep.Side == step.Side && otherStep.End >= nearEnd;
                }
            }

            if (!goesOn)
            {
                found.Add(new PhaseMarker(step.Side, (float)step.Start));
            }
        }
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

    private InvalidDataException Error(string message)
    {
        return new InvalidDataException(_path + " " + message);
    }

    public BlendSpaceBuilder(string path, BlendSpaceFile file, IAnimationAssets assets)
    {
        _path = path;
        _file = file;
        _assets = assets;
    }
}
