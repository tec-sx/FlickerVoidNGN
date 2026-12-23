using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Game;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// A tool that draws a shape of points over the ground, kept in one row of an entity: a road, an area, a river. A click adds a point at
/// the end, or between two on the line there; a drag moves one; Delete takes the hot one away and Backspace the last. Each is one undo
/// step, and Escape ends the shape so the next click starts another.
/// </summary>
public abstract class LandscapePointsTool : LandscapeTool
{
    private const float PointPixels = 9;
    private const float LinePixels = 7;
    private const float HandlePixels = 4.5f;

    private readonly List<Vector3> _points = new List<Vector3>();
    private LandscapeMode? _mode;
    private SceneEntity? _entity;
    private bool _isDragging;
    private Vector3 _dragged;

    // The row and the place the points were read from: an edit or an undo puts others there.
    private JsonNode? _readRow;
    private JsonNode? _readPlace;

    /// <summary>The kind of the row the shape is kept in.</summary>
    public abstract string Kind { get; }

    /// <summary>The row's field with the points.</summary>
    protected abstract string PointsField { get; }

    /// <summary>What a new shape's entity is called.</summary>
    protected abstract string ShapeName { get; }

    /// <summary>Whether the last point joins the first, and a point is written as x and z alone.</summary>
    protected abstract bool IsOutline { get; }

    /// <summary>The fewest points the row holds; a shape with fewer is not in the scene yet.</summary>
    protected abstract int LeastPoints { get; }

    protected abstract int MostPoints { get; }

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
    public IReadOnlyList<Vector3> Points
    {
        get { return _points; }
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
        _isDragging = false;
        Drop();
    }

    public override void PointerPressed(in LandscapeBrush brush)
    {
        Follow();
        int point = FindPoint();
        if (point < 0)
        {
            int place = FindLine();
            if (place < 0)
            {
                place = _points.Count;
            }

            if (_points.Count >= MostPoints)
            {
                return;
            }

            _points.Insert(place, brush.Point);
            point = place;
            Place(place, true);
        }

        Hot = point;
        _isDragging = true;
        _dragged = _points[point];
        Told();
    }

    public override void Update(in LandscapeBrush brush)
    {
        if (!_isDragging)
        {
            Follow();
            return;
        }

        if (!brush.IsOverGround || Hot < 0 || Hot >= _points.Count)
        {
            return;
        }

        // Its place on the sculpted ground, not on the shape it lays there itself.
        Vector3 place = OnGround(brush.Point);
        if (Vector3.DistanceSquared(place, _dragged) < 1e-6f || Mode.IsNearPress)
        {
            return;
        }

        _dragged = place;
        _points[Hot] = place;
        Place(Hot, false);
    }

    public override void PointerReleased(in LandscapeBrush brush)
    {
        _isDragging = false;
        Told();
    }

    public override bool PressKey(ViewportKey key, ChordModifiers modifiers)
    {
        if (modifiers != ChordModifiers.None || _isDragging)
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
        if (_isDragging)
        {
            _isDragging = false;
            // The scene's step is taken back by the mode; the points are read from the row again.
            Hot = -1;
            _points.Clear();
            _readRow = null;
            return true;
        }

        if (_points.Count == 0)
        {
            return false;
        }

        Drop();
        return true;
    }

    public override void Draw(OverlayBuilder overlay, in LandscapeBrush brush)
    {
        int count = _points.Count;
        for (int i = 0; i + 1 < count; i++)
        {
            LandscapeMarks.AddDraped(overlay, Mode, _points[i], _points[i + 1], LandscapeMarks.Hot, OverlayLines.Bold);
        }

        if (IsOutline && count > 2)
        {
            LandscapeMarks.AddDraped(overlay, Mode, _points[count - 1], _points[0], LandscapeMarks.Hot, OverlayLines.Bold);
        }

        DrawEdges(overlay);
        for (int i = 0; i < count; i++)
        {
            Vector4 fill = LandscapeMarks.Cold;
            if (i == Hot)
            {
                fill = LandscapeMarks.Hot;
            }

            Vector3 place = _points[i];
            place.Y = Mode.GetHeight(place.X, place.Z, place.Y);
            overlay.AddHandle(place, HandlePixels, fill, LandscapeMarks.Hot);
        }

        if (_isDragging || !brush.IsOverGround || FindPoint() >= 0)
        {
            return;
        }

        // Where a click would put a point.
        overlay.AddDot(brush.Point, 3, LandscapeMarks.Hot);
        if (count > 0 && FindLine() < 0)
        {
            LandscapeMarks.AddDraped(overlay, Mode, _points[count - 1], brush.Point, LandscapeMarks.Guide, OverlayLines.Thin, true);
        }
    }

    /// <summary>The row a new shape starts with, without its points.</summary>
    protected abstract JsonObject CreateRow();

    /// <summary>Its own marks: a road's edges, where an area fades out.</summary>
    protected virtual void DrawEdges(OverlayBuilder overlay)
    {
    }

    /// <summary>Another shape was taken, or the one in hand changed: the panel reads it again.</summary>
    protected virtual void Told()
    {
    }

    /// <summary>A number of the shape's row, or what a new one has.</summary>
    protected double ReadNumber(string field, double otherwise)
    {
        JsonObject? row = Row;
        if (row is null || row[field] is not JsonValue value)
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

    // The scene's selection says which shape is in hand; its row is read each frame, so an undo or an edit in the inspector shows.
    private void Follow()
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
        ReadPoints();
        if (isOther)
        {
            Hot = -1;
        }

        Told();
    }

    private void ReadPoints()
    {
        _points.Clear();
        JsonObject? row = Row;
        JsonArray? points = null;
        if (row is not null)
        {
            points = row[PointsField] as JsonArray;
        }

        if (points is null || _entity is null)
        {
            return;
        }

        Matrix4x4 place = GetPlace(_entity);
        for (int i = 0; i < points.Count; i++)
        {
            JsonArray? numbers = points[i] as JsonArray;
            if (numbers is null || numbers.Count < 2)
            {
                continue;
            }

            Vector3 point = new Vector3(ReadAt(numbers, 0), 0, ReadAt(numbers, numbers.Count - 1));
            if (!IsOutline)
            {
                point.Y = ReadAt(numbers, 1);
            }

            _points.Add(Vector3.Transform(point, place));
        }

        if (Hot >= _points.Count)
        {
            Hot = -1;
        }
    }

    private void Place(int index, bool isNew)
    {
        if (isNew)
        {
            _points[index] = OnGround(_points[index]);
        }

        if (_entity is null)
        {
            if (_points.Count >= LeastPoints)
            {
                AddShape();
            }

            return;
        }

        if (isNew)
        {
            PointAdded(index);
        }

        WritePoints();
    }

    /// <summary>A point was put into the row's list at the place, for what else the row keeps for each point.</summary>
    protected virtual void PointAdded(int index)
    {
    }

    protected virtual void PointRemoved(int index)
    {
    }

    private void AddShape()
    {
        JsonObject row = CreateRow();
        Vector3 origin = _points[0];
        Matrix4x4 place = Matrix4x4.CreateTranslation(origin);
        row[PointsField] = MakePoints(place);
        JsonObject transform = new JsonObject();
        transform["position"] = new JsonArray(Round(origin.X), Round(origin.Y), Round(origin.Z));
        JsonObject entry = new JsonObject();
        entry["name"] = Mode.Scene.MakeName(ShapeName);
        entry["transform"] = transform;
        entry[Kind] = row;
        _entity = Mode.Scene.AddEntity(entry);
        Mode.Scene.Selection.Select(_entity);
    }

    private void WritePoints()
    {
        Matrix4x4 place = GetPlace(_entity!);
        JsonArray points = MakePoints(place);
        WriteField(PointsField, points);
    }

    private JsonArray MakePoints(Matrix4x4 place)
    {
        Matrix4x4 back;
        Matrix4x4.Invert(place, out back);
        JsonArray points = new JsonArray();
        for (int i = 0; i < _points.Count; i++)
        {
            Vector3 point = Vector3.Transform(_points[i], back);
            JsonArray numbers = new JsonArray(Round(point.X));
            if (!IsOutline)
            {
                numbers.Add(Round(point.Y));
            }

            numbers.Add(Round(point.Z));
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
            return;
        }

        if (_points.Count <= LeastPoints)
        {
            Mode.Scene.DestroyEntity(_entity);
            Drop();
            return;
        }

        Mode.History.BeginGroup("Remove point");
        _points.RemoveAt(index);
        PointRemoved(index);
        WritePoints();
        Mode.History.EndGroup();
        Hot = Math.Min(index, _points.Count - 1);
        Told();
    }

    /// <summary>Ends the shape in hand; the next click starts another.</summary>
    private void Drop()
    {
        _points.Clear();
        Hot = -1;
        if (_entity is not null && Mode.Scene.Selection.Selected == _entity)
        {
            Mode.Scene.Selection.Select(null);
        }

        _entity = null;
        Told();
    }

    private int FindPoint()
    {
        int nearest = -1;
        float least = PointPixels;
        for (int i = 0; i < _points.Count; i++)
        {
            Vector3 place = _points[i];
            place.Y = Mode.GetHeight(place.X, place.Z, place.Y);
            float distance = Mode.MeasurePixels(place, place);
            if (distance < least)
            {
                least = distance;
                nearest = i;
            }
        }

        return nearest;
    }

    // The place in the list a point on the line there would take, or -1 where no line is.
    private int FindLine()
    {
        int lines = _points.Count - 1;
        if (IsOutline && _points.Count > 2)
        {
            lines = _points.Count;
        }

        for (int i = 0; i < lines; i++)
        {
            Vector3 from = _points[i];
            Vector3 to = _points[(i + 1) % _points.Count];
            from.Y = Mode.GetHeight(from.X, from.Z, from.Y);
            to.Y = Mode.GetHeight(to.X, to.Z, to.Y);
            if (Mode.MeasurePixels(from, to) < LinePixels)
            {
                return i + 1;
            }
        }

        return -1;
    }

    private Vector3 OnGround(Vector3 point)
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

    private static float ReadAt(JsonArray numbers, int index)
    {
        JsonNode? number = numbers[index];
        if (number is null)
        {
            return 0;
        }

        string text = number.ToJsonString();
        return float.Parse(text, CultureInfo.InvariantCulture);
    }

    // Centimetres are enough for a hand, and keep the file short.
    private static double Round(float value)
    {
        return Math.Round(value, 2);
    }
}
