using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Game;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// A tool that draws a shape of points over the ground, kept in one row of an entity: a road, an area, a river, a lake. A click adds a
/// point at the end, or between two on the line there; a drag moves one, with Shift up and down; the bar across the hot one sets its
/// width; Delete takes it away, Backspace the last. Each is one undo step, and Escape ends the shape so the next click starts another.
/// </summary>
public abstract class LandscapePointsTool : LandscapeTool
{
    protected const float PointPixels = 9;
    protected const float HandlePixels = 4.5f;

    private const float LinePixels = 7;
    private const int MostLinePieces = 512;
    private const float LeastWidth = 0.5f;
    private const float MostWidth = 200;

    private readonly List<LandscapePoint> _points = new List<LandscapePoint>();

    // The curve through the points, or the outline's sides, about a metre apart, each with the point before it and the share to the next.
    private readonly List<Vector3> _line = new List<Vector3>();
    private readonly List<float> _lineAlong = new List<float>();
    private LandscapeMode? _mode;
    private SceneEntity? _entity;
    private LandscapeHandleType _held;
    private Vector3 _dragged;
    private float _lift;

    // The row and the place the points were read from: an edit or an undo puts others there.
    private JsonNode? _readRow;
    private JsonNode? _readPlace;
    private JsonObject? _shown;

    /// <summary>The kind of the row the shape is kept in.</summary>
    public abstract string Kind { get; }

    /// <summary>The row's field with the points.</summary>
    protected abstract string PointsField { get; }

    /// <summary>What a new shape's entity is called.</summary>
    protected abstract string ShapeName { get; }

    /// <summary>Whether the last point joins the first, and a point is written as x and z alone; else it is a line with a width.</summary>
    protected abstract bool IsOutline { get; }

    /// <summary>The fewest points the row holds; a shape with fewer is not in the scene yet.</summary>
    protected abstract int LeastPoints { get; }

    protected abstract int MostPoints { get; }

    /// <summary>Whether a point's width, depth and speed are written after its place.</summary>
    protected virtual bool HasFlow
    {
        get { return false; }
    }

    /// <summary>Whether its marks lie on the ground; those of water lie on its surface.</summary>
    protected virtual bool IsDraped
    {
        get { return true; }
    }

    /// <summary>Metres past a line's edge to where the ground is as it was, for the marks.</summary>
    protected virtual float BankWidth
    {
        get { return 0; }
    }

    public override bool UsesBrush
    {
        get { return false; }
    }

    /// <summary>The shape's entity, or null while none is chosen or it has too few points to be one.</summary>
    public SceneEntity? Entity
    {
        get { return _entity; }
    }

    /// <summary>The number of the point in hand or pressed last, or -1.</summary>
    public int Hot { get; private set; } = -1;

    /// <summary>The shape's points in the world.</summary>
    public IReadOnlyList<LandscapePoint> Points
    {
        get { return _points; }
    }

    /// <summary>The curve through the points, about a metre between two places.</summary>
    protected IReadOnlyList<Vector3> Line
    {
        get { return _line; }
    }

    /// <summary>What a drag holds.</summary>
    protected LandscapeHandleType Held
    {
        get { return _held; }
    }

    /// <summary>The mode it was last taken in.</summary>
    protected LandscapeMode Mode
    {
        get { return _mode!; }
    }

    /// <summary>The row of the shape, or null while there is none.</summary>
    protected JsonObject? Row
    {
        get
        {
            if (_entity is null)
            {
                return null;
            }

            return _entity.Entry[Kind] as JsonObject;
        }
    }

    public override bool Edits(SceneEntity entity)
    {
        return entity.Entry[Kind] is not null;
    }

    public override void Chosen(LandscapeMode mode)
    {
        _mode = mode;
        Follow();
    }

    public override void Left()
    {
        _held = LandscapeHandleType.None;
        Drop();
    }

    public override void PointerPressed(in LandscapeBrush brush)
    {
        Follow();
        int point = Hot;
        float least = PointPixels;
        LandscapeHandleType held = FindHandle(ref point, ref least);
        if (held == LandscapeHandleType.None && !Begin(in brush, out held))
        {
            Vector3 place;
            point = _points.Count;
            float along = FindLine(out place);
            if ((along < 0 && !TryFindPlace(in brush, out place)) || _points.Count >= MostPoints)
            {
                return;
            }

            LandscapePoint added = MakePoint(place);
            if (along >= 0)
            {
                point = (int)along + 1;
                added = Blend(along, place);
            }

            _points.Insert(point, added);
            held = LandscapeHandleType.Point;
            Place();
        }

        Hot = point;
        _held = held;
        if (held == LandscapeHandleType.Point)
        {
            _dragged = _points[point].Place;
            _lift = _dragged.Y - OnGround(_dragged).Y;
        }

        Told();
    }

    public override void Update(in LandscapeBrush brush)
    {
        if (_held == LandscapeHandleType.None)
        {
            Follow();
            return;
        }

        if (!Mode.IsNearPress)
        {
            Drag(_held, in brush);
        }
    }

    public override void PointerReleased(in LandscapeBrush brush)
    {
        _held = LandscapeHandleType.None;
        Told();
    }

    public override bool PressKey(ViewportKey key, ChordModifiers modifiers)
    {
        if (_held != LandscapeHandleType.None)
        {
            return false;
        }

        if (key == ViewportKey.Tab && _points.Count > 0 && (modifiers == ChordModifiers.None || modifiers == ChordModifiers.Shift))
        {
            int step = 1;
            if (modifiers == ChordModifiers.Shift)
            {
                step = _points.Count - 1;
            }

            Hot = (Math.Max(Hot, 0) + step) % _points.Count;
            Told();
            return true;
        }

        if (modifiers != ChordModifiers.None)
        {
            return false;
        }

        switch (key)
        {
            case ViewportKey.Enter:
                Drop();
                return true;
            case ViewportKey.Backspace:
                RemovePoint(_points.Count - 1);
                return true;
            case ViewportKey.Delete:
                RemovePoint(Hot);
                return true;
            default:
                return false;
        }
    }

    public override bool Cancel()
    {
        if (_held != LandscapeHandleType.None)
        {
            _held = LandscapeHandleType.None;
            // The scene's step is taken back by the mode; the points are read from the row again.
            Hot = -1;
            _points.Clear();
            _line.Clear();
            _readRow = null;
            return true;
        }

        if (_points.Count == 0 && _entity is null)
        {
            return false;
        }

        Drop();
        return true;
    }

    public override void Draw(OverlayBuilder overlay, in LandscapeBrush brush)
    {
        for (int i = 0; i + 1 < _line.Count; i++)
        {
            AddMark(overlay, _line[i], _line[i + 1], LandscapeMarks.Hot, OverlayLines.Bold, false);
        }

        if (!IsOutline)
        {
            DrawEdges(overlay);
        }

        int hot = Hot;
        for (int i = 0; i < _points.Count; i++)
        {
            Vector4 fill = LandscapeMarks.Cold;
            if (i == hot)
            {
                fill = LandscapeMarks.Hot;
            }

            Vector3 mark = GetMark(_points[i].Place);
            overlay.AddHandle(mark, HandlePixels, fill, LandscapeMarks.Hot);
        }

        if (hot >= 0 && hot < _points.Count)
        {
            DrawHandles(overlay, hot);
        }

        int near = hot;
        float least = PointPixels;
        Vector3 next;
        if (_held != LandscapeHandleType.None || FindHandle(ref near, ref least) != LandscapeHandleType.None || !TryFindPlace(in brush, out next))
        {
            return;
        }

        // Where a click would put a point.
        Vector3 on;
        if (FindLine(out on) >= 0)
        {
            overlay.AddDot(GetMark(on), 3, LandscapeMarks.Hot);
            return;
        }

        overlay.AddDot(GetMark(next), 3, LandscapeMarks.Hot);
        if (_points.Count > 0)
        {
            Vector3 last = _points[_points.Count - 1].Place;
            AddMark(overlay, last, next, LandscapeMarks.Guide, OverlayLines.Thin, true);
        }
    }

    /// <summary>The row a new shape starts with, without its points.</summary>
    protected abstract JsonObject CreateRow();

    /// <summary>A point added at the end, with the numbers the panel has for it.</summary>
    protected virtual LandscapePoint MakePoint(Vector3 place)
    {
        LandscapePoint point = default;
        point.Place = place;
        return point;
    }

    /// <summary>A press with nothing under it: true when the tool does something else with it than adding a point.</summary>
    protected virtual bool Begin(in LandscapeBrush brush, out LandscapeHandleType held)
    {
        held = LandscapeHandleType.None;
        return false;
    }

    /// <summary>The handle nearest to the pointer, the point it is of, and how many pixels away it is.</summary>
    protected virtual LandscapeHandleType FindHandle(ref int point, ref float least)
    {
        LandscapeHandleType found = LandscapeHandleType.None;
        if (!IsOutline && point >= 0 && point < _points.Count)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 end = GetMark(FindEdge(point, side));
                if (Mode.IsNearer(end, ref least))
                {
                    found = LandscapeHandleType.Width;
                }
            }
        }

        for (int i = 0; i < _points.Count; i++)
        {
            Vector3 mark = GetMark(_points[i].Place);
            if (Mode.IsNearer(mark, ref least))
            {
                found = LandscapeHandleType.Point;
                point = i;
            }
        }

        return found;
    }

    /// <summary>A frame of a drag that left its press.</summary>
    protected virtual void Drag(LandscapeHandleType held, in LandscapeBrush brush)
    {
        if (Hot < 0 || Hot >= _points.Count)
        {
            return;
        }

        LandscapePoint point = _points[Hot];
        Vector3 mark = GetMark(point.Place);
        if (held == LandscapeHandleType.Width)
        {
            Vector3 at;
            if (Mode.TryPickLevel(mark.Y, out at))
            {
                float half = MathF.Abs(Vector3.Dot(at - mark, FindAside(Hot)));
                point.Width = Math.Clamp(MathF.Round(half * 20) / 10, LeastWidth, MostWidth);
                SetPoint(Hot, in point);
            }

            return;
        }

        Vector3 place = point.Place;
        float height;
        if (brush.IsSmoothing && !IsOutline)
        {
            if (!Mode.TryPickHeight(place, out height))
            {
                return;
            }

            place.Y = height;
        }
        else
        {
            // Its place on the sculpted ground, not on the shape it lays there itself, as far over it as it was.
            if (!TryFindPlace(in brush, out place))
            {
                return;
            }

            if (!IsOutline)
            {
                place.Y += _lift;
            }
        }

        place = Hold(Hot, place);
        if (Vector3.DistanceSquared(place, _dragged) < 1e-6f)
        {
            return;
        }

        _dragged = place;
        point.Place = place;
        SetPoint(Hot, in point);
    }

    /// <summary>The handles of the hot point beside its own: the bar as wide as the shape is there.</summary>
    protected virtual void DrawHandles(OverlayBuilder overlay, int point)
    {
        if (IsOutline)
        {
            return;
        }

        Vector3 left = GetMark(FindEdge(point, -1));
        Vector3 right = GetMark(FindEdge(point, 1));
        overlay.AddLine(left, right, LandscapeMarks.Hot, OverlayLines.Handle);
        overlay.AddDot(left, HandlePixels, LandscapeMarks.Hot);
        overlay.AddDot(right, HandlePixels, LandscapeMarks.Hot);
    }

    /// <summary>Where a point may stand; a river's never over the one before it.</summary>
    protected virtual Vector3 Hold(int point, Vector3 place)
    {
        return place;
    }

    /// <summary>The place under the pointer a point would take.</summary>
    protected virtual bool TryFindPlace(in LandscapeBrush brush, out Vector3 place)
    {
        place = OnGround(brush.Point);
        return brush.IsOverGround;
    }

    /// <summary>Another shape was taken, or the one in hand changed: the panel reads it again.</summary>
    protected virtual void Told()
    {
    }

    /// <summary>Sizes a row keeps beside its points, a road's widths.</summary>
    protected virtual void ReadSizes(JsonObject row, Span<LandscapePoint> points)
    {
    }

    protected virtual void WriteSizes(JsonObject row, ReadOnlySpan<LandscapePoint> points)
    {
    }

    /// <summary>How many points it has, which one is hot, or how many it still needs, in few words.</summary>
    protected string DescribePoints()
    {
        if (_entity is null)
        {
            return _points.Count + " of " + LeastPoints + " points";
        }

        if (Hot >= 0)
        {
            return "Point " + (Hot + 1) + " of " + _points.Count;
        }

        return _points.Count + " points";
    }

    /// <summary>The hot point, or the last one while none is.</summary>
    public bool TryGetPoint(out LandscapePoint point)
    {
        point = default;
        if (_points.Count == 0)
        {
            return false;
        }

        int index = Hot;
        if (index < 0 || index >= _points.Count)
        {
            index = _points.Count - 1;
        }

        point = _points[index];
        return true;
    }

    /// <summary>Gives the hot point a width, a depth or a speed, or every point while none is hot.</summary>
    public void SetSize(LandscapeHandleType size, float value)
    {
        for (int i = 0; i < _points.Count; i++)
        {
            if (Hot >= 0 && i != Hot)
            {
                continue;
            }

            LandscapePoint point = _points[i];
            switch (size)
            {
                case LandscapeHandleType.Width:
                    point.Width = value;
                    break;
                case LandscapeHandleType.Depth:
                    point.Depth = value;
                    break;
                default:
                    point.Speed = value;
                    break;
            }

            _points[i] = point;
        }

        LayLine();
        WritePoints();
    }

    /// <summary>Moves the hot point up or down.</summary>
    public void SetHeight(float height)
    {
        if (Hot < 0 || Hot >= _points.Count)
        {
            return;
        }

        LandscapePoint point = _points[Hot];
        point.Place.Y = height;
        point.Place = Hold(Hot, point.Place);
        SetPoint(Hot, in point);
    }

    /// <summary>A field of the shape's row, or what its kind has for it; null without a shape.</summary>
    protected JsonNode? ReadField(string field)
    {
        JsonObject? row = Row;
        if (row is null)
        {
            return null;
        }

        if (row[field] is null && _shown is not null)
        {
            return _shown[field];
        }

        return row[field];
    }

    /// <summary>A number of the shape's row, or what a new one has.</summary>
    protected double ReadNumber(string field, double otherwise)
    {
        JsonValue? value = ReadField(field) as JsonValue;
        if (value is null)
        {
            return otherwise;
        }

        double number;
        if (value.TryGetValue(out number))
        {
            return number;
        }

        return double.Parse(value.ToJsonString(), CultureInfo.InvariantCulture);
    }

    /// <summary>Sets a field of the shape's row, live and as an undo step; nothing without a shape.</summary>
    protected void WriteField(string field, JsonNode value)
    {
        JsonObject? row = Row;
        if (row is null || _entity is null)
        {
            return;
        }

        JsonObject changed = (JsonObject)row.DeepClone();
        changed[field] = value;
        Mode.Scene.SetComponent(_entity, Kind, changed);
    }

    /// <summary>Puts other points in the place of those there are.</summary>
    protected void ReplacePoints(ReadOnlySpan<Vector3> places)
    {
        _points.Clear();
        for (int i = 0; i < places.Length; i++)
        {
            LandscapePoint point = MakePoint(places[i]);
            _points.Add(point);
        }

        Hot = -1;
        Place();
    }

    /// <summary>The way across the line at a point, level and to the right of the way it runs.</summary>
    protected Vector3 FindAside(int point)
    {
        int before = -1;
        int after = -1;
        for (int i = 0; i < _lineAlong.Count; i++)
        {
            if (_lineAlong[i] < point - 0.001f)
            {
                before = i;
            }
            else if (after < 0 && _lineAlong[i] > point + 0.001f)
            {
                after = i;
            }
        }

        if (before < 0)
        {
            before = 0;
        }

        if (after < 0)
        {
            after = _line.Count - 1;
        }

        if (after <= before)
        {
            return Vector3.UnitX;
        }

        return Across(_line[after] - _line[before]);
    }

    /// <summary>A mark's place: on the ground, or where the point is.</summary>
    protected Vector3 GetMark(Vector3 place)
    {
        if (IsDraped)
        {
            place.Y = Mode.GetHeight(place.X, place.Z, place.Y);
        }

        return place;
    }

    protected void AddMark(OverlayBuilder overlay, Vector3 from, Vector3 to, Vector4 color, float width, bool isDashed)
    {
        if (IsDraped)
        {
            LandscapeMarks.AddDraped(overlay, Mode, from, to, color, width, isDashed);
        }
        else if (isDashed)
        {
            overlay.AddDashedLine(from, to, color, width);
        }
        else
        {
            overlay.AddLine(from, to, color, width);
        }
    }

    protected void SetPoint(int index, in LandscapePoint point)
    {
        _points[index] = point;
        Place();
    }

    /// <summary>Follows what the scene has selected: that shape is in hand, and its row is read each frame, so an undo or an edit in the inspector shows.</summary>
    protected void Follow()
    {
        SceneEntity? selected = Mode.Scene.Selection.Selected;
        if (selected is not null && (!Mode.Scene.IsAlive(selected) || !Edits(selected)))
        {
            selected = null;
        }

        if (selected is null && _entity is null)
        {
            return;
        }

        bool isOther = selected != _entity;
        _entity = selected;
        JsonNode? row = Row;
        JsonNode? place = null;
        if (selected is not null)
        {
            place = selected.Entry[SceneEntity.TransformKey];
        }

        if (!isOther && row == _readRow && place == _readPlace)
        {
            return;
        }

        _readRow = row;
        _readPlace = place;
        _shown = null;
        if (selected is not null)
        {
            _shown = Mode.Scene.GetShownComponent(selected, Kind);
        }

        ReadPoints();
        if (isOther)
        {
            Hot = -1;
        }

        Told();
    }

    /// <summary>Ends the shape in hand; the next click starts another.</summary>
    protected void Drop()
    {
        _points.Clear();
        _line.Clear();
        _lineAlong.Clear();
        Hot = -1;
        if (_entity is not null && Mode.Scene.Selection.Selected == _entity)
        {
            Mode.Scene.Selection.Select(null);
        }

        _entity = null;
        Told();
    }

    /// <summary>Where a new shape's entity stands.</summary>
    protected virtual Vector3 FindOrigin()
    {
        return _points[0].Place;
    }

    /// <summary>Puts the shape's entity into the scene, once it has the points for one.</summary>
    protected void AddShape()
    {
        JsonObject row = CreateRow();
        Vector3 origin = FindOrigin();
        Matrix4x4 place = Matrix4x4.CreateTranslation(origin);
        if (MostPoints > 0)
        {
            row[PointsField] = MakePoints(place);
            WriteSizes(row, CollectionsMarshal.AsSpan(_points));
        }

        JsonObject transform = new JsonObject();
        transform["position"] = new JsonArray(Round(origin.X), Round(origin.Y), Round(origin.Z));
        JsonObject entry = new JsonObject();
        entry["name"] = Mode.Scene.MakeName(ShapeName);
        entry["transform"] = transform;
        entry[Kind] = row;
        _entity = Mode.Scene.AddEntity(entry);
        Mode.Scene.Selection.Select(_entity);
    }

    // Lays the line anew, and writes the points once there are enough of them.
    private void Place()
    {
        LayLine();
        if (_entity is not null)
        {
            WritePoints();
        }
        else if (_points.Count >= LeastPoints)
        {
            AddShape();
        }
    }

    private void ReadPoints()
    {
        _points.Clear();
        JsonObject? row = Row;
        JsonArray? points = null;
        if (row is not null && PointsField.Length > 0)
        {
            points = row[PointsField] as JsonArray;
        }

        if (points is not null && _entity is not null)
        {
            Matrix4x4 place = GetPlace(_entity);
            for (int i = 0; i < points.Count; i++)
            {
                JsonArray? numbers = points[i] as JsonArray;
                if (numbers is not null && numbers.Count >= 2)
                {
                    LandscapePoint point = ReadPoint(numbers);
                    point.Place = Vector3.Transform(point.Place, place);
                    _points.Add(point);
                }
            }

            ReadSizes(row!, CollectionsMarshal.AsSpan(_points));
        }

        if (Hot >= _points.Count)
        {
            Hot = -1;
        }

        LayLine();
    }

    private LandscapePoint ReadPoint(JsonArray numbers)
    {
        LandscapePoint point = default;
        point.Place.X = ReadAt(numbers, 0);
        if (IsOutline)
        {
            point.Place.Z = ReadAt(numbers, 1);
            return point;
        }

        point.Place.Y = ReadAt(numbers, 1);
        point.Place.Z = ReadAt(numbers, 2);
        if (HasFlow)
        {
            point.Width = ReadAt(numbers, 3);
            point.Depth = ReadAt(numbers, 4);
            point.Speed = ReadAt(numbers, 5);
        }

        return point;
    }

    private void WritePoints()
    {
        JsonObject? row = Row;
        if (row is null || _entity is null)
        {
            return;
        }

        Matrix4x4 place = GetPlace(_entity);
        JsonObject changed = (JsonObject)row.DeepClone();
        changed[PointsField] = MakePoints(place);
        WriteSizes(changed, CollectionsMarshal.AsSpan(_points));
        Mode.Scene.SetComponent(_entity, Kind, changed);
        _readRow = Row;
        Told();
    }

    private JsonArray MakePoints(Matrix4x4 place)
    {
        Matrix4x4 back;
        Matrix4x4.Invert(place, out back);
        JsonArray points = new JsonArray();
        for (int i = 0; i < _points.Count; i++)
        {
            LandscapePoint point = _points[i];
            Vector3 at = Vector3.Transform(point.Place, back);
            JsonArray numbers = new JsonArray(Round(at.X));
            if (!IsOutline)
            {
                numbers.Add(Round(at.Y));
            }

            numbers.Add(Round(at.Z));
            if (HasFlow)
            {
                numbers.Add(Round(point.Width));
                numbers.Add(Round(point.Depth));
                numbers.Add(Round(point.Speed));
            }

            points.Add(numbers);
        }

        return points;
    }

    private void RemovePoint(int index)
    {
        if (index < 0 || index >= _points.Count)
        {
            return;
        }

        if (_entity is null)
        {
            _points.RemoveAt(index);
            LayLine();
            return;
        }

        if (_points.Count <= LeastPoints)
        {
            Mode.Scene.DestroyEntity(_entity);
            Drop();
            return;
        }

        _points.RemoveAt(index);
        Hot = Math.Min(index, _points.Count - 1);
        LayLine();
        WritePoints();
    }

    private void LayLine()
    {
        _line.Clear();
        _lineAlong.Clear();
        int count = _points.Count;
        if (count < 2)
        {
            return;
        }

        if (IsOutline)
        {
            int corners = count;
            if (count > 2)
            {
                corners++;
            }

            for (int i = 0; i < corners; i++)
            {
                _line.Add(_points[i % count].Place);
                _lineAlong.Add(i);
            }

            return;
        }

        Vector3[] places = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            places[i] = _points[i].Place;
        }

        Rail rail = new Rail(places, false);
        int next = 1;
        int pieces = Math.Clamp((int)MathF.Ceiling(rail.Length), count, MostLinePieces);
        for (int i = 0; i <= pieces; i++)
        {
            float along = rail.Length * i / pieces;
            while (next < count - 1 && rail.GetPointDistance(next) < along)
            {
                next++;
            }

            float from = rail.GetPointDistance(next - 1);
            float apart = rail.GetPointDistance(next) - from;
            float share = 0;
            if (apart > 0)
            {
                share = Math.Clamp((along - from) / apart, 0, 1);
            }

            _line.Add(rail.GetPoint(along));
            _lineAlong.Add(next - 1 + share);
        }

        if (!IsDraped)
        {
            RunDown();
        }
    }

    // Water never climbs: between two points the surface goes no lower than the lower one, and past a point no higher than it was.
    private void RunDown()
    {
        float top = _line[0].Y;
        for (int i = 0; i < _line.Count; i++)
        {
            int before = Math.Min((int)_lineAlong[i], _points.Count - 2);
            float lowest = MathF.Min(_points[before].Place.Y, _points[before + 1].Place.Y);
            Vector3 place = _line[i];
            top = MathF.Min(top, MathF.Max(place.Y, lowest));
            place.Y = top;
            _line[i] = place;
        }
    }

    private void DrawEdges(OverlayBuilder overlay)
    {
        float bank = BankWidth;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 lastEdge = default;
            Vector3 lastBank = default;
            for (int i = 0; i < _line.Count; i++)
            {
                int before = Math.Max(i - 1, 0);
                int after = Math.Min(i + 1, _line.Count - 1);
                Vector3 aside = Across(_line[after] - _line[before]) * side;
                float half = Blend(_lineAlong[i], _line[i]).Width / 2;
                Vector3 edge = _line[i] + (aside * half);
                Vector3 far = _line[i] + (aside * (half + bank));
                if (i > 0)
                {
                    AddMark(overlay, lastEdge, edge, LandscapeMarks.Guide, OverlayLines.Thin, false);
                    if (bank > 0 && i % 2 == 0)
                    {
                        LandscapeMarks.AddDraped(overlay, Mode, lastBank, far, LandscapeMarks.Guide, OverlayLines.Thin);
                    }
                }

                lastEdge = edge;
                lastBank = far;
            }
        }
    }

    // An end of the bar across a point.
    private Vector3 FindEdge(int point, int side)
    {
        LandscapePoint at = _points[point];
        return at.Place + (FindAside(point) * (at.Width / 2 * side));
    }

    // The point between two of the shape's, so far along it.
    private LandscapePoint Blend(float along, Vector3 place)
    {
        int before = Math.Clamp((int)along, 0, _points.Count - 1);
        int after = (before + 1) % _points.Count;
        float share = along - before;
        LandscapePoint from = _points[before];
        LandscapePoint to = _points[after];
        LandscapePoint point = default;
        point.Place = place;
        point.Width = Tidy(float.Lerp(from.Width, to.Width, share));
        point.Depth = Tidy(float.Lerp(from.Depth, to.Depth, share));
        point.Speed = Tidy(float.Lerp(from.Speed, to.Speed, share));
        return point;
    }

    // How far along the shape its line is under the pointer, with the place there, or -1 where no line is.
    private float FindLine(out Vector3 place)
    {
        place = default;
        for (int i = 0; i + 1 < _line.Count; i++)
        {
            Vector3 from = GetMark(_line[i]);
            Vector3 to = GetMark(_line[i + 1]);
            float share;
            if (Mode.MeasurePixels(from, to, out share) < LinePixels)
            {
                place = Vector3.Lerp(_line[i], _line[i + 1], share);
                float next = _lineAlong[i + 1];
                float along = float.Lerp(_lineAlong[i], next, share);
                return MathF.Min(along, _points.Count - 0.001f);
            }
        }

        return -1;
    }

    /// <summary>The place on the sculpted ground, or itself where there is none.</summary>
    protected Vector3 OnGround(Vector3 point)
    {
        float height;
        if (Mode.Ground.TryGetBaseHeight(point.X, point.Z, out height))
        {
            point.Y = height;
        }

        return point;
    }

    private Matrix4x4 GetPlace(SceneEntity entity)
    {
        Transform transform = Mode.Scene.GetWorldTransform(entity);
        Matrix4x4 turned = Matrix4x4.CreateFromQuaternion(transform.Rotation);
        Matrix4x4 scaled = Matrix4x4.CreateScale(transform.Scale);
        return scaled * turned * Matrix4x4.CreateTranslation(transform.Position);
    }

    private static Vector3 Across(Vector3 way)
    {
        Vector3 aside = new Vector3(-way.Z, 0, way.X);
        if (aside.LengthSquared() < 1e-6f)
        {
            return Vector3.Zero;
        }

        return Vector3.Normalize(aside);
    }

    private static float ReadAt(JsonArray numbers, int index)
    {
        if (index >= numbers.Count || numbers[index] is null)
        {
            return 0;
        }

        string text = numbers[index]!.ToJsonString();
        return float.Parse(text, CultureInfo.InvariantCulture);
    }

    private static float Tidy(float value)
    {
        return MathF.Round(value, 2);
    }

    // Centimetres are enough for a hand, and keep the file short.
    protected static double Round(float value)
    {
        return Math.Round(value, 2);
    }
}
