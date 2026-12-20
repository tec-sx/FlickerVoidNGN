using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// The points, edges and faces selected in a solid while its mesh is edited, as in Blender: clicks select elements of the current
/// kind, and the other kinds follow from them: a point mode selection holds the edges and faces whose points are all selected, an
/// edge mode one the points of its edges and the faces whose edges are all selected, a face mode one its edges and points.
/// Changing the kind keeps what follows from the old selection. Hidden elements (H) are not selected, picked or drawn until shown again.
/// </summary>
public sealed class MeshSelection
{
    private SolidMesh _solid;
    private MeshTopology _topology;
    private readonly HashSet<int> _points = [];
    private readonly HashSet<SolidEdge> _edges = [];
    private readonly HashSet<int> _faces = [];
    private readonly HashSet<int> _hiddenPoints = new HashSet<int>();
    private readonly HashSet<SolidEdge> _hiddenEdges = new HashSet<SolidEdge>();
    private readonly HashSet<int> _hiddenFaces = new HashSet<int>();

    /// <summary>The points in the order clicked, as Blender's selection history, which Merge At First and At Last read.</summary>
    private readonly List<int> _picked = new List<int>();

    public MeshSelection(SolidMesh solid)
    {
        _solid = solid;
        _topology = new MeshTopology(solid);
    }

    /// <summary>The kind of element a click selects.</summary>
    public MeshElement Element { get; private set; }

    public IReadOnlySet<int> Points => _points;

    public IReadOnlySet<SolidEdge> Edges => _edges;

    public IReadOnlySet<int> Faces => _faces;

    /// <summary>The first point clicked that is still selected; -1 for none.</summary>
    public int FirstPicked
    {
        get
        {
            for (int index = 0; index < _picked.Count; index++)
            {
                if (_points.Contains(_picked[index]))
                {
                    return _picked[index];
                }
            }

            return -1;
        }
    }

    /// <summary>The last point clicked that is still selected, Blender's active point; -1 for none.</summary>
    public int LastPicked
    {
        get
        {
            for (int index = _picked.Count - 1; index >= 0; index--)
            {
                if (_points.Contains(_picked[index]))
                {
                    return _picked[index];
                }
            }

            return -1;
        }
    }

    public IReadOnlySet<int> HiddenPoints
    {
        get { return _hiddenPoints; }
    }

    public IReadOnlySet<SolidEdge> HiddenEdges
    {
        get { return _hiddenEdges; }
    }

    public IReadOnlySet<int> HiddenFaces
    {
        get { return _hiddenFaces; }
    }

    /// <summary>
    /// Moves the selection to another copy of the solid, such as one with its points moved, when it has the same faces; returns
    /// false, leaving the selection as it is, for a solid with others.
    /// </summary>
    public bool TryFollow(SolidMesh solid)
    {
        if (solid.Points.Count != _solid.Points.Count || solid.Faces.Count != _solid.Faces.Count)
        {
            return false;
        }

        for (int face = 0; face < solid.Faces.Count; face++)
        {
            if (!solid.Faces[face].SequenceEqual(_solid.Faces[face]))
            {
                return false;
            }
        }

        _solid = solid;
        _topology = new MeshTopology(solid);
        return true;
    }

    /// <summary>Makes clicks select this kind of element, keeping what follows from the selection so far.</summary>
    public void SetElement(MeshElement element)
    {
        Element = element;
        Flush();
    }

    /// <summary>
    /// Selects the element hit, replacing the selection, or toggling it in the selection when <paramref name="additive"/> (Shift);
    /// nothing hit clears the selection, unless additive.
    /// </summary>
    public void Select(MeshHit? hit, bool additive)
    {
        if (hit is not { } found)
        {
            if (!additive)
            {
                Clear();
            }

            return;
        }

        if (!additive)
        {
            ClearPrimary();
        }

        switch (found.Element)
        {
            case MeshElement.Point:
                Toggle(_points, found.Index, additive);
                _picked.Remove(found.Index);
                if (_points.Contains(found.Index))
                {
                    _picked.Add(found.Index);
                }

                break;
            case MeshElement.Edge:
                Toggle(_edges, found.Edge, additive);
                break;
            default:
                Toggle(_faces, found.Index, additive);
                break;
        }

        Flush();
    }

    /// <summary>
    /// Selects the loop through the element hit (Alt+click): the edge loop through an edge, the strip of faces across the edge
    /// nearest the mouse of a face; a point has none. Added to the selection when <paramref name="additive"/>.
    /// </summary>
    public void SelectLoop(MeshHit hit, bool additive)
    {
        if (hit.Element == MeshElement.Point)
        {
            return;
        }

        if (!additive)
        {
            ClearPrimary();
        }

        if (hit.Element == MeshElement.Edge)
        {
            IReadOnlyList<SolidEdge> loop = _topology.GetEdgeLoop(hit.Edge);
            _edges.UnionWith(loop);
        }
        else
        {
            IReadOnlyList<int> loop = _topology.GetFaceLoop(hit.Edge);
            _faces.UnionWith(loop);
        }

        _edges.ExceptWith(_hiddenEdges);
        _faces.ExceptWith(_hiddenFaces);
        Flush();
    }

    /// <summary>Selects exactly these faces, in face mode.</summary>
    public void SelectFaces(IEnumerable<int> faces)
    {
        ClearPrimary();
        Element = MeshElement.Face;
        _faces.UnionWith(faces);
        Flush();
    }

    /// <summary>Selects exactly these edges, in edge mode.</summary>
    public void SelectEdges(IEnumerable<SolidEdge> edges)
    {
        ClearPrimary();
        Element = MeshElement.Edge;
        _edges.UnionWith(edges);
        Flush();
    }

    /// <summary>Selects exactly these points, in point mode.</summary>
    public void SelectPoints(IEnumerable<int> points)
    {
        ClearPrimary();
        Element = MeshElement.Point;
        _points.UnionWith(points);
        Flush();
    }

    /// <summary>
    /// Selects what a box drawn over the view holds, of the current kind (points or faces by number, edges by their ends), replacing
    /// the selection or added to it when <paramref name="additive"/>.
    /// </summary>
    public void SelectBoxed(IEnumerable<int> numbers, IEnumerable<SolidEdge> edges, bool additive)
    {
        if (!additive)
        {
            ClearPrimary();
        }

        if (Element == MeshElement.Point)
        {
            _points.UnionWith(numbers);
        }
        else if (Element == MeshElement.Edge)
        {
            _edges.UnionWith(edges);
        }
        else
        {
            _faces.UnionWith(numbers);
        }

        _points.ExceptWith(_hiddenPoints);
        _edges.ExceptWith(_hiddenEdges);
        _faces.ExceptWith(_hiddenFaces);
        Flush();
    }

    /// <summary>Selects every shown element of the current kind (A).</summary>
    public void SelectAll()
    {
        int[] picked = _picked.ToArray();
        ClearPrimary();
        _picked.AddRange(picked);
        AddShown(false);
        Flush();
    }

    /// <summary>Selects the shown elements of the current kind that were not selected, and lets go of those that were (Ctrl+I).</summary>
    public void InvertSelection()
    {
        AddShown(true);
        Flush();
    }

    /// <summary>
    /// Hides the selected elements of the current kind, or with <paramref name="unselected"/> the others, as Blender's Hide (H, Shift+H):
    /// a hidden point hides its edges and faces, a hidden edge its faces, and an edge or point is hidden once every face it touches
    /// is. What is hidden is no longer selected. False when nothing was hidden.
    /// </summary>
    public bool Hide(bool unselected)
    {
        bool changed = false;
        if (Element == MeshElement.Point)
        {
            for (int point = 0; point < _solid.Points.Count; point++)
            {
                bool selected = _points.Contains(point);
                if (selected != unselected && _hiddenPoints.Add(point))
                {
                    changed = true;
                }
            }
        }
        else if (Element == MeshElement.Edge)
        {
            IReadOnlyList<SolidEdge> edges = _topology.Edges;
            for (int index = 0; index < edges.Count; index++)
            {
                bool selected = _edges.Contains(edges[index]);
                if (selected != unselected && _hiddenEdges.Add(edges[index]))
                {
                    changed = true;
                }
            }
        }
        else
        {
            for (int face = 0; face < _solid.Faces.Count; face++)
            {
                bool selected = _faces.Contains(face);
                if (selected != unselected && _hiddenFaces.Add(face))
                {
                    changed = true;
                }
            }
        }

        if (!changed)
        {
            return false;
        }

        SpreadHidden();
        _points.ExceptWith(_hiddenPoints);
        _edges.ExceptWith(_hiddenEdges);
        _faces.ExceptWith(_hiddenFaces);
        Flush();
        return true;
    }

    /// <summary>Shows everything hidden and selects what was hidden of the current kind, beside the selection (Alt+H). False when nothing was hidden.</summary>
    public bool Reveal()
    {
        if (_hiddenPoints.Count == 0 && _hiddenEdges.Count == 0 && _hiddenFaces.Count == 0)
        {
            return false;
        }

        if (Element == MeshElement.Point)
        {
            _points.UnionWith(_hiddenPoints);
        }
        else if (Element == MeshElement.Edge)
        {
            _edges.UnionWith(_hiddenEdges);
        }
        else
        {
            _faces.UnionWith(_hiddenFaces);
        }

        _hiddenPoints.Clear();
        _hiddenEdges.Clear();
        _hiddenFaces.Clear();
        Flush();
        return true;
    }

    /// <summary>
    /// Hides in this solid what was hidden in another one before an edit, where it still is: points at the same places, and edges and
    /// faces on those points; what the edit moved or made shows.
    /// </summary>
    public void KeepHidden(MeshSelection before)
    {
        if (before._hiddenPoints.Count == 0 && before._hiddenEdges.Count == 0 && before._hiddenFaces.Count == 0)
        {
            return;
        }

        Dictionary<PlaceKey, int> places = new Dictionary<PlaceKey, int>();
        for (int point = 0; point < _solid.Points.Count; point++)
        {
            PlaceKey key = new PlaceKey(_solid.Points[point]);
            places.TryAdd(key, point);
        }

        IReadOnlyList<Vector3> oldPoints = before._solid.Points;
        int[] map = new int[oldPoints.Count];
        for (int point = 0; point < oldPoints.Count; point++)
        {
            PlaceKey key = new PlaceKey(oldPoints[point]);
            int found;
            if (!places.TryGetValue(key, out found))
            {
                found = -1;
            }

            map[point] = found;
        }

        foreach (int point in before._hiddenPoints)
        {
            if (map[point] >= 0)
            {
                _hiddenPoints.Add(map[point]);
            }
        }

        foreach (SolidEdge edge in before._hiddenEdges)
        {
            int a = map[edge.A];
            int b = map[edge.B];
            if (a < 0 || b < 0)
            {
                continue;
            }

            SolidEdge moved = SolidEdge.Of(a, b);
            if (_topology.Has(moved))
            {
                _hiddenEdges.Add(moved);
            }
        }

        KeepHiddenFaces(before, map);
        _points.ExceptWith(_hiddenPoints);
        _edges.ExceptWith(_hiddenEdges);
        _faces.ExceptWith(_hiddenFaces);
        Flush();
    }

    public void Clear()
    {
        ClearPrimary();
        Flush();
    }

    // Adds the shown elements of the current kind to its selection, or with invert toggles each of them.
    private void AddShown(bool invert)
    {
        if (Element == MeshElement.Point)
        {
            for (int point = 0; point < _solid.Points.Count; point++)
            {
                if (!_hiddenPoints.Contains(point))
                {
                    Toggle(_points, point, invert);
                }
            }
        }
        else if (Element == MeshElement.Edge)
        {
            IReadOnlyList<SolidEdge> edges = _topology.Edges;
            for (int index = 0; index < edges.Count; index++)
            {
                if (!_hiddenEdges.Contains(edges[index]))
                {
                    Toggle(_edges, edges[index], invert);
                }
            }
        }
        else
        {
            for (int face = 0; face < _solid.Faces.Count; face++)
            {
                if (!_hiddenFaces.Contains(face))
                {
                    Toggle(_faces, face, invert);
                }
            }
        }
    }

    // A face goes with a hidden corner or edge, an edge with a hidden end or once both its faces are, a point once all its edges are.
    private void SpreadHidden()
    {
        for (int face = 0; face < _solid.Faces.Count; face++)
        {
            if (HasHiddenPart(face))
            {
                _hiddenFaces.Add(face);
            }
        }

        IReadOnlyList<SolidEdge> edges = _topology.Edges;
        for (int index = 0; index < edges.Count; index++)
        {
            SolidEdge edge = edges[index];
            bool endHidden = _hiddenPoints.Contains(edge.A) || _hiddenPoints.Contains(edge.B);
            int along = _topology.GetAlong(edge);
            int back = _topology.GetBack(edge);
            bool alongHidden = along < 0 || _hiddenFaces.Contains(along);
            bool backHidden = back < 0 || _hiddenFaces.Contains(back);
            bool facesHidden = alongHidden && backHidden;
            if (endHidden || facesHidden)
            {
                _hiddenEdges.Add(edge);
            }
        }

        for (int point = 0; point < _solid.Points.Count; point++)
        {
            List<SolidEdge> pointEdges = _topology.GetPointEdges(point);
            bool allHidden = pointEdges.Count > 0;
            for (int index = 0; index < pointEdges.Count; index++)
            {
                if (!_hiddenEdges.Contains(pointEdges[index]))
                {
                    allHidden = false;
                    break;
                }
            }

            if (allHidden)
            {
                _hiddenPoints.Add(point);
            }
        }
    }

    private bool HasHiddenPart(int face)
    {
        IReadOnlyList<int> corners = _solid.Faces[face];
        for (int corner = 0; corner < corners.Count; corner++)
        {
            if (_hiddenPoints.Contains(corners[corner]))
            {
                return true;
            }
        }

        List<SolidEdge> faceEdges = _topology.GetFaceEdges(face);
        for (int index = 0; index < faceEdges.Count; index++)
        {
            if (_hiddenEdges.Contains(faceEdges[index]))
            {
                return true;
            }
        }

        return false;
    }

    // The faces hidden before whose corners all still are, on the same points of this solid.
    private void KeepHiddenFaces(MeshSelection before, int[] map)
    {
        foreach (int face in before._hiddenFaces)
        {
            IReadOnlyList<int> corners = before._solid.Faces[face];
            HashSet<int> moved = new HashSet<int>();
            bool placed = true;
            for (int corner = 0; corner < corners.Count; corner++)
            {
                int point = map[corners[corner]];
                if (point < 0)
                {
                    placed = false;
                    break;
                }

                moved.Add(point);
            }

            if (!placed)
            {
                continue;
            }

            for (int other = 0; other < _solid.Faces.Count; other++)
            {
                IReadOnlyList<int> otherCorners = _solid.Faces[other];
                if (otherCorners.Count == moved.Count && HasAll(moved, otherCorners))
                {
                    _hiddenFaces.Add(other);
                    break;
                }
            }
        }
    }

    private static bool HasAll(HashSet<int> points, IReadOnlyList<int> corners)
    {
        for (int corner = 0; corner < corners.Count; corner++)
        {
            if (!points.Contains(corners[corner]))
            {
                return false;
            }
        }

        return true;
    }

    private static void Toggle<T>(HashSet<T> set, T item, bool additive)
    {
        if (additive && set.Remove(item))
        {
            return;
        }

        set.Add(item);
    }

    /// <summary>Empties what the current kind holds; the other kinds follow in <see cref="Flush"/>.</summary>
    private void ClearPrimary()
    {
        _picked.Clear();
        _points.Clear();
        _edges.Clear();
        _faces.Clear();
    }

    /// <summary>Brings the other two kinds in line with the one the mode selects, which the mode's own kind decides.</summary>
    private void Flush()
    {
        switch (Element)
        {
            case MeshElement.Point:
                FlushFromPoints();
                break;
            case MeshElement.Edge:
                FlushFromEdges();
                break;
            default:
                FlushFromFaces();
                break;
        }
    }

    private void FlushFromPoints()
    {
        _edges.Clear();
        foreach (SolidEdge edge in _topology.Edges)
        {
            if (_points.Contains(edge.A) && _points.Contains(edge.B) && !_hiddenEdges.Contains(edge))
            {
                _edges.Add(edge);
            }
        }

        _faces.Clear();
        for (int face = 0; face < _solid.Faces.Count; face++)
        {
            if (_solid.Faces[face].All(_points.Contains) && !_hiddenFaces.Contains(face))
            {
                _faces.Add(face);
            }
        }
    }

    private void FlushFromEdges()
    {
        _points.Clear();
        foreach (SolidEdge edge in _edges)
        {
            _points.Add(edge.A);
            _points.Add(edge.B);
        }

        _faces.Clear();
        for (int face = 0; face < _solid.Faces.Count; face++)
        {
            if (_topology.GetFaceEdges(face).All(_edges.Contains) && !_hiddenFaces.Contains(face))
            {
                _faces.Add(face);
            }
        }
    }

    private void FlushFromFaces()
    {
        _edges.Clear();
        _points.Clear();
        foreach (int face in _faces)
        {
            _edges.UnionWith(_topology.GetFaceEdges(face));
            _points.UnionWith(_solid.Faces[face]);
        }
    }

    /// <summary>A place in the solid to a tenth of a millimetre, for finding a point again in an edited copy.</summary>
    private readonly struct PlaceKey : IEquatable<PlaceKey>
    {
        private const float Steps = 10000;

        private readonly int _x;
        private readonly int _y;
        private readonly int _z;

        public PlaceKey(Vector3 place)
        {
            _x = (int)MathF.Round(place.X * Steps);
            _y = (int)MathF.Round(place.Y * Steps);
            _z = (int)MathF.Round(place.Z * Steps);
        }

        public bool Equals(PlaceKey other)
        {
            return _x == other._x && _y == other._y && _z == other._z;
        }

        public override bool Equals(object? other)
        {
            if (other is PlaceKey)
            {
                return Equals((PlaceKey)other);
            }

            return false;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(_x, _y, _z);
        }
    }
}
