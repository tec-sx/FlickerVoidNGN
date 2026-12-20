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

    /// <summary>The edge or face clicked last, Blender's active element in edge and face modes, which a shortest path starts from.</summary>
    private SolidEdge _activeEdge;
    private bool _hasActiveEdge;
    private int _activeFace = -1;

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
                _hasActiveEdge = _edges.Contains(found.Edge);
                _activeEdge = found.Edge;
                break;
            default:
                Toggle(_faces, found.Index, additive);
                _activeFace = -1;
                if (_faces.Contains(found.Index))
                {
                    _activeFace = found.Index;
                }

                break;
        }

        Flush();
    }

    /// <summary>
    /// Selects the loop through the edge hit (Alt+click), as Blender's Loop Select: in point and edge modes the edge loop, or the rim of
    /// the hole when the edge is on one; in face mode the strip of faces across the edge. Added to the selection when
    /// <paramref name="additive"/> (Shift+Alt), or taken out of it when the edge was selected already.
    /// </summary>
    public void SelectLoop(MeshHit hit, bool additive)
    {
        SolidEdge edge = hit.Edge;
        if (!_topology.Has(edge))
        {
            return;
        }

        if (Element == MeshElement.Face)
        {
            List<int> faces = _topology.GetFaceLoop(edge);
            SetFaces(faces, additive, edge);
            return;
        }

        List<SolidEdge> loop;
        if (_topology.IsBoundary(edge))
        {
            loop = GetRim(edge);
        }
        else
        {
            loop = _topology.GetEdgeLoop(edge);
        }

        SetEdges(loop, additive, edge);
    }

    /// <summary>
    /// Selects the ring through the edge hit (Ctrl+Alt+click), as Blender's Edge Ring Select: the edges across the quads beside it in
    /// point and edge modes; in face mode, as in Blender, the strip of faces, as a loop.
    /// </summary>
    public void SelectRing(MeshHit hit, bool additive)
    {
        SolidEdge edge = hit.Edge;
        if (!_topology.Has(edge))
        {
            return;
        }

        if (Element == MeshElement.Face)
        {
            List<int> faces = _topology.GetFaceLoop(edge);
            SetFaces(faces, additive, edge);
            return;
        }

        List<SolidEdge> ring = _topology.GetEdgeRing(edge);
        SetEdges(ring, additive, edge);
    }

    /// <summary>
    /// Selects the shortest path from the active element to the one hit (Ctrl+click), as Blender's Pick Shortest Path: the path is
    /// selected, or taken out when all of it was selected, and the element hit becomes the active one. With no active element, or no
    /// way to it, the element hit alone is toggled; with nothing selected it is selected.
    /// </summary>
    public void SelectPath(MeshHit hit)
    {
        if (_points.Count == 0)
        {
            Select(hit, true);
            return;
        }

        if (hit.Element == MeshElement.Point)
        {
            SelectPointPath(hit);
        }
        else if (hit.Element == MeshElement.Edge)
        {
            SelectEdgePath(hit);
        }
        else
        {
            SelectFacePath(hit);
        }

        Flush();
    }

    /// <summary>
    /// Selects everything joined by edges to the element hit (L), as Blender's Select Linked Pick with no delimit, or with
    /// <paramref name="deselect"/> (Shift+L) takes it out of the selection.
    /// </summary>
    public void SelectLinked(MeshHit hit, bool deselect)
    {
        int start;
        if (hit.Element == MeshElement.Point)
        {
            start = hit.Index;
        }
        else if (hit.Element == MeshElement.Edge)
        {
            start = hit.Edge.A;
        }
        else
        {
            start = _solid.Faces[hit.Index][0];
        }

        HashSet<int> linked = MeshPath.GetLinked(_topology, start, _hiddenEdges);
        SetLinked(linked, !deselect);
    }

    /// <summary>Selects everything joined by edges to the selection (Ctrl+L), as Blender's Select Linked All.</summary>
    public void SelectLinkedToSelection()
    {
        HashSet<int> linked = new HashSet<int>();
        foreach (int point in _points)
        {
            if (linked.Contains(point))
            {
                continue;
            }

            HashSet<int> found = MeshPath.GetLinked(_topology, point, _hiddenEdges);
            linked.UnionWith(found);
        }

        SetLinked(linked, true);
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
        bool hasActiveEdge = _hasActiveEdge;
        int activeFace = _activeFace;
        ClearPrimary();
        _picked.AddRange(picked);
        _hasActiveEdge = hasActiveEdge;
        _activeFace = activeFace;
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

    // Selects the walked edges (their points in point mode), or takes them out when additive and the clicked edge was selected.
    private void SetEdges(List<SolidEdge> edges, bool additive, SolidEdge clicked)
    {
        bool select = !(additive && _edges.Contains(clicked));
        if (!additive)
        {
            ClearPrimary();
        }

        for (int index = 0; index < edges.Count; index++)
        {
            SolidEdge edge = edges[index];
            if (_hiddenEdges.Contains(edge))
            {
                continue;
            }

            if (Element == MeshElement.Point)
            {
                SetMember(_points, edge.A, select);
                SetMember(_points, edge.B, select);
            }
            else
            {
                SetMember(_edges, edge, select);
            }
        }

        if (Element == MeshElement.Edge)
        {
            _hasActiveEdge = select;
            _activeEdge = clicked;
        }

        Flush();
    }

    // Selects the walked faces, or takes them out when additive and the clicked edge was selected.
    private void SetFaces(List<int> faces, bool additive, SolidEdge clicked)
    {
        bool select = !(additive && _edges.Contains(clicked));
        if (!additive)
        {
            ClearPrimary();
        }

        for (int index = 0; index < faces.Count; index++)
        {
            if (!_hiddenFaces.Contains(faces[index]))
            {
                SetMember(_faces, faces[index], select);
            }
        }

        Flush();
    }

    // The edges of the hole whose rim runs along the edge, or the edge alone when its rim touches another.
    private List<SolidEdge> GetRim(SolidEdge edge)
    {
        List<SolidEdge> rim = new List<SolidEdge>();
        List<int[]> holes = MeshFill.FindHoles(_solid);
        for (int hole = 0; hole < holes.Count; hole++)
        {
            int[] points = holes[hole];
            bool along = false;
            for (int index = 0; index < points.Length; index++)
            {
                int next = points[(index + 1) % points.Length];
                SolidEdge step = SolidEdge.Of(points[index], next);
                rim.Add(step);
                if (step == edge)
                {
                    along = true;
                }
            }

            if (along)
            {
                return rim;
            }

            rim.Clear();
        }

        rim.Add(edge);
        return rim;
    }

    // Selects or takes out the elements of the current kind on the linked points: points, edges with both ends, faces on them.
    private void SetLinked(HashSet<int> linked, bool select)
    {
        if (Element == MeshElement.Point)
        {
            foreach (int point in linked)
            {
                if (!_hiddenPoints.Contains(point))
                {
                    SetMember(_points, point, select);
                }
            }
        }
        else if (Element == MeshElement.Edge)
        {
            IReadOnlyList<SolidEdge> edges = _topology.Edges;
            for (int index = 0; index < edges.Count; index++)
            {
                SolidEdge edge = edges[index];
                if (linked.Contains(edge.A) && !_hiddenEdges.Contains(edge))
                {
                    SetMember(_edges, edge, select);
                }
            }
        }
        else
        {
            for (int face = 0; face < _solid.Faces.Count; face++)
            {
                int corner = _solid.Faces[face][0];
                if (linked.Contains(corner) && !_hiddenFaces.Contains(face))
                {
                    SetMember(_faces, face, select);
                }
            }
        }

        Flush();
    }

    private void SelectPointPath(MeshHit hit)
    {
        int active = LastPicked;
        int target = hit.Index;
        List<int>? path = null;
        if (active >= 0 && active != target)
        {
            path = MeshPath.FindPoints(_solid, _topology, active, target, _hiddenPoints);
        }

        if (path is null)
        {
            Toggle(_points, target, true);
        }
        else
        {
            bool select = !ContainsAll(_points, path);
            for (int index = 0; index < path.Count; index++)
            {
                SetMember(_points, path[index], select);
            }

            _picked.Remove(active);
        }

        _picked.Remove(target);
        if (_points.Contains(target))
        {
            _picked.Add(target);
        }
    }

    private void SelectEdgePath(MeshHit hit)
    {
        SolidEdge target = hit.Edge;
        List<SolidEdge>? path = null;
        if (_hasActiveEdge && _edges.Contains(_activeEdge) && _activeEdge != target)
        {
            path = MeshPath.FindEdges(_solid, _topology, _activeEdge, target, _hiddenEdges);
        }

        if (path is null)
        {
            Toggle(_edges, target, true);
        }
        else
        {
            bool select = !ContainsAll(_edges, path);
            for (int index = 0; index < path.Count; index++)
            {
                SetMember(_edges, path[index], select);
            }
        }

        _hasActiveEdge = _edges.Contains(target);
        _activeEdge = target;
    }

    private void SelectFacePath(MeshHit hit)
    {
        int target = hit.Index;
        List<int>? path = null;
        if (_activeFace >= 0 && _faces.Contains(_activeFace) && _activeFace != target)
        {
            path = MeshPath.FindFaces(_solid, _topology, _activeFace, target, _hiddenFaces);
        }

        if (path is null)
        {
            Toggle(_faces, target, true);
        }
        else
        {
            bool select = !ContainsAll(_faces, path);
            for (int index = 0; index < path.Count; index++)
            {
                SetMember(_faces, path[index], select);
            }
        }

        _activeFace = -1;
        if (_faces.Contains(target))
        {
            _activeFace = target;
        }
    }

    private static bool ContainsAll<T>(HashSet<T> set, List<T> items)
    {
        for (int index = 0; index < items.Count; index++)
        {
            if (!set.Contains(items[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static void SetMember<T>(HashSet<T> set, T item, bool select)
    {
        if (select)
        {
            set.Add(item);
        }
        else
        {
            set.Remove(item);
        }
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
        _hasActiveEdge = false;
        _activeFace = -1;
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
