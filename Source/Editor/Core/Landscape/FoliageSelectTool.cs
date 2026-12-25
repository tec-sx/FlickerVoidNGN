using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Editor.Core.Landscape;

/// <summary>
/// Picks painted plants to move, turn, size, replace or delete: a click picks the nearest under the pointer, a drag from
/// bare ground those in its box, Shift adds to them, and a drag of one slides them over the ground.
/// </summary>
public sealed class FoliageSelectTool : LandscapeTool
{
    // How far from the pointer a plant's stem may be on the screen, and in the world from the ground under it.
    private const float PickPixels = 24;
    private const float PickReach = 48;

    private readonly FoliageToolSettings _settings;
    private readonly List<PickedPlant> _picked = new List<PickedPlant>();
    private readonly List<PickedPlant> _before = new List<PickedPlant>();
    private LandscapeMode? _mode;
    private Vector3 _from;
    private bool _isDragging;
    private bool _isBoxing;

    public FoliageSelectTool(FoliageToolSettings settings)
    {
        _settings = settings;
    }

    /// <summary>The plants picked.</summary>
    public IReadOnlyList<PickedPlant> Picked
    {
        get { return _picked; }
    }

    public override string Id
    {
        get { return "Foliage.Select"; }
    }

    public override string Name
    {
        get { return "Select"; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.Select); }
    }

    public override bool UsesBrush
    {
        get { return false; }
    }

    public override KeyChord DefaultKey
    {
        get { return new KeyChord(ViewportKey.Q); }
    }

    public override string Hint
    {
        get { return "Click a painted plant or drag a box round some, Shift adds; drag to move them, Delete takes them away."; }
    }

    public override object? Panel
    {
        get { return _settings; }
    }

    public override string? FindProblem(LandscapeMode mode)
    {
        return FoliageTools.FindProblem(mode);
    }

    public override void Chosen(LandscapeMode mode)
    {
        _mode = mode;
        _picked.Clear();
        _settings.Show(mode, FoliageToolType.Select, null, this);
    }

    public override void Left()
    {
        _mode!.Plants.End();
        _picked.Clear();
        _isDragging = false;
        _isBoxing = false;
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        PickedPlant found;
        bool isHit = TryPick(brush.Point, out found);
        int held = -1;
        if (isHit)
        {
            held = FindPicked(found.Place);
        }

        if (brush.IsSmoothing)
        {
            if (held >= 0)
            {
                _picked.RemoveAt(held);
            }
            else if (isHit)
            {
                _picked.Add(found);
            }
        }
        else if (held < 0)
        {
            _picked.Clear();
            if (isHit)
            {
                _picked.Add(found);
            }
        }

        _settings.Tell();
        _from = brush.Point;
        if (!isHit)
        {
            _isBoxing = brush.IsOnSurface;
            return;
        }

        if (_picked.Count == 0)
        {
            return;
        }

        _isDragging = true;
        _before.Clear();
        _before.AddRange(_picked);
        _mode!.Plants.Begin("Move plants");
    }

    public override void Update(in ToolBrush brush)
    {
        _settings.DrawPicture();
        if (!_isDragging)
        {
            DropGone();
            return;
        }

        if (!brush.IsOnSurface || _mode!.IsNearPress)
        {
            return;
        }

        Vector3 way = brush.Point - _from;
        way.Y = 0;
        List<PickedPlant> moved = new List<PickedPlant>();
        for (int i = 0; i < _before.Count; i++)
        {
            PickedPlant plant = _before[i];
            plant.Place += way;
            moved.Add(plant);
        }

        Stand(moved, true);
    }

    public override void PointerReleased(in ToolBrush brush)
    {
        if (_isBoxing)
        {
            _isBoxing = false;
            if (!_mode!.IsNearPress)
            {
                PickInside(brush.Point);
            }

            _settings.Tell();
            return;
        }

        _isDragging = false;
        _mode!.Plants.End();
        _settings.Tell();
    }

    public override bool PressKey(ViewportKey key, ChordModifiers modifiers)
    {
        if (key != ViewportKey.Delete || _isDragging || _picked.Count == 0)
        {
            return false;
        }

        Delete();
        _settings.Tell();
        return true;
    }

    public override bool Cancel()
    {
        if (_isBoxing)
        {
            _isBoxing = false;
            return true;
        }

        if (_isDragging)
        {
            _isDragging = false;
            _mode!.Plants.Cancel();
            _picked.Clear();
            _picked.AddRange(_before);
            return true;
        }

        if (_picked.Count == 0)
        {
            return false;
        }

        _picked.Clear();
        _settings.Tell();
        return true;
    }

    public override void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
        if (_isBoxing && !_mode!.IsNearPress)
        {
            DrawBox(overlay, brush.Point);
        }

        FoliageExtension? extension = _mode!.Plants.Extension;
        if (extension is null || _picked.Count == 0)
        {
            return;
        }

        SceneEntity? entity = _mode.Plants.FindEntity();
        PlantRule[] palette = _mode.Plants.GetRules(entity);
        for (int i = 0; i < _picked.Count; i++)
        {
            PickedPlant plant = _picked[i];
            if (plant.Copy.Entry >= palette.Length)
            {
                continue;
            }

            float scale = plant.Copy.GetScale();
            Vector3 top = plant.Place + (Vector3.UnitY * extension.Brush.FindHeight(in palette[plant.Copy.Entry]) * scale);
            float radius = extension.Brush.FindRadius(in palette[plant.Copy.Entry]) * scale;
            LandscapeMarks.AddRing(overlay, plant.Place, radius, LandscapeMarks.Hot);
            overlay.AddLine(plant.Place, top, LandscapeMarks.Guide, OverlayLines.Thin);
        }
    }

    /// <summary>The scale of those picked; not a number when they differ.</summary>
    public double ReadScale()
    {
        double read = double.NaN;
        for (int i = 0; i < _picked.Count; i++)
        {
            double scale = Math.Round(_picked[i].Copy.GetScale(), 2);
            if (i > 0 && scale != read)
            {
                return double.NaN;
            }

            read = scale;
        }

        return read;
    }

    /// <summary>The degrees those picked are turned; not a number when they differ.</summary>
    public double ReadTurn()
    {
        double read = double.NaN;
        for (int i = 0; i < _picked.Count; i++)
        {
            double turn = Math.Round(float.RadiansToDegrees(_picked[i].Copy.GetTurn()));
            if (i > 0 && turn != read)
            {
                return double.NaN;
            }

            read = turn;
        }

        return read;
    }

    public void SetScale(float scale)
    {
        Change("Size plants", -1, scale, float.NaN);
    }

    public void SetTurn(float degrees)
    {
        float turn = float.DegreesToRadians(degrees);
        Change("Turn plants", -1, float.NaN, turn);
    }

    /// <summary>Makes plants of the rule's of those picked, where they stand.</summary>
    public void Replace(in PlantRule rule)
    {
        PlantRule[] rules = new PlantRule[] { rule };
        int[] entries = new int[1];
        string problem;
        if (_picked.Count == 0 || _mode!.Plants.Field is null)
        {
            return;
        }

        _mode.History.BeginGroup("Replace plants");
        if (_mode.Plants.Prepare(rules, entries, out problem) is not null)
        {
            Change("Replace plants", entries[0], float.NaN, float.NaN);
        }

        _mode.History.EndGroup();
    }

    public void Delete()
    {
        _mode!.Plants.Begin("Delete plants");
        List<PickedPlant> none = new List<PickedPlant>();
        Stand(none, false);
        _mode.Plants.End();
    }

    private void Change(string name, int entry, float scale, float turn)
    {
        if (_picked.Count == 0)
        {
            return;
        }

        List<PickedPlant> changed = new List<PickedPlant>();
        for (int i = 0; i < _picked.Count; i++)
        {
            PickedPlant plant = _picked[i];
            int shown = plant.Copy.Entry;
            float size = plant.Copy.GetScale();
            float turned = plant.Copy.GetTurn();
            if (entry >= 0)
            {
                shown = entry;
            }

            if (!float.IsNaN(scale))
            {
                size = scale;
            }

            if (!float.IsNaN(turn))
            {
                turned = turn;
            }

            plant.Copy = FieldCopy.Make(plant.Place.X, plant.Place.Y, plant.Place.Z, turned, size, shown, plant.Copy.Variant, plant.Copy.IsOnBody, true);
            changed.Add(plant);
        }

        _mode!.Plants.Begin(name);
        Stand(changed, false);
        _mode.Plants.End();
    }

    // Takes those picked away and stands these in their place, on the ground where they were moved.
    private void Stand(List<PickedPlant> plants, bool isMoved)
    {
        FoliageDocument document = _mode!.Plants;
        FoliageField? field = document.Field;
        FoliageExtension? extension = document.Extension;
        if (field is null || extension is null)
        {
            return;
        }

        FieldBrush brush = extension.Brush;
        for (int i = 0; i < _picked.Count; i++)
        {
            FieldCopy taken;
            Vector3 place = _picked[i].Place;
            document.Touch(place.X, place.Z, 0);
            brush.Take(field, place.X, place.Z, out taken);
        }

        List<PickedPlant> stand = new List<PickedPlant>();
        for (int i = 0; i < plants.Count; i++)
        {
            PickedPlant plant = plants[i];
            bool onBody = plant.Copy.IsOnBody;
            if (isMoved)
            {
                Vector3 ground;
                Vector3 normal;
                if (brush.TryFindGround(plant.Place.X, plant.Place.Z, plant.Place.Y, PickReach, out ground, out normal, out onBody))
                {
                    plant.Place = ground;
                }
            }

            document.Touch(plant.Place.X, plant.Place.Z, 0);
            if (brush.Place(field, plant.Copy.Entry, plant.Place, plant.Copy.GetTurn(), plant.Copy.GetScale(), plant.Copy.Variant, onBody))
            {
                plant.Copy = FindCopy(field, plant.Place);
                stand.Add(plant);
            }
        }

        _picked.Clear();
        _picked.AddRange(stand);
    }

    private static FieldCopy FindCopy(FoliageField field, Vector3 place)
    {
        int found = field.Find(place.X, place.Z);
        if (found < 0)
        {
            return default;
        }

        int column = FoliageField.FindCell(place.X);
        int row = FoliageField.FindCell(place.Z);
        return field.Get(column, row)[found];
    }

    // An undo or a stroke may have taken some.
    private void DropGone()
    {
        if (_picked.Count == 0)
        {
            return;
        }

        FoliageField? field = _mode!.Plants.Field;
        int count = _picked.Count;
        for (int i = _picked.Count - 1; i >= 0; i--)
        {
            if (field is null || field.Find(_picked[i].Place.X, _picked[i].Place.Z) < 0)
            {
                _picked.RemoveAt(i);
            }
        }

        if (_picked.Count != count)
        {
            _settings.Tell();
        }
    }

    private int FindPicked(Vector3 place)
    {
        for (int i = 0; i < _picked.Count; i++)
        {
            if (_picked[i].Place.X == place.X && _picked[i].Place.Z == place.Z)
            {
                return i;
            }
        }

        return -1;
    }

    // The box lies on the ground with its sides along the view's, from where it was pressed.
    private void FindBox(Vector3 to, out Vector3 right, out Vector3 away, out float wide, out float deep)
    {
        right = _mode!.Camera.Right;
        right.Y = 0;
        right = Vector3.Normalize(right);
        away = Vector3.Cross(Vector3.UnitY, right);
        Vector3 across = to - _from;
        wide = Vector3.Dot(across, right);
        deep = Vector3.Dot(across, away);
    }

    private void DrawBox(OverlayBuilder overlay, Vector3 to)
    {
        Vector3 right;
        Vector3 away;
        float wide;
        float deep;
        FindBox(to, out right, out away, out wide, out deep);
        Vector3 beside = _from + (right * wide);
        Vector3 behind = _from + (away * deep);
        Vector3 opposite = beside + (away * deep);
        LandscapeMarks.AddDraped(overlay, _mode!, _from, beside, LandscapeMarks.Hot, OverlayLines.Thin);
        LandscapeMarks.AddDraped(overlay, _mode!, beside, opposite, LandscapeMarks.Hot, OverlayLines.Thin);
        LandscapeMarks.AddDraped(overlay, _mode!, opposite, behind, LandscapeMarks.Hot, OverlayLines.Thin);
        LandscapeMarks.AddDraped(overlay, _mode!, behind, _from, LandscapeMarks.Hot, OverlayLines.Thin);
    }

    // Adds the plants that stand in the box to those picked, which a press without Shift had let go.
    private void PickInside(Vector3 to)
    {
        FoliageField? field = _mode!.Plants.Field;
        if (field is null)
        {
            return;
        }

        Vector3 right;
        Vector3 away;
        float wide;
        float deep;
        FindBox(to, out right, out away, out wide, out deep);
        float reach = MathF.Sqrt((wide * wide) + (deep * deep));
        int lastRow = FoliageField.FindCell(_from.Z + reach);
        int lastColumn = FoliageField.FindCell(_from.X + reach);
        for (int row = FoliageField.FindCell(_from.Z - reach); row <= lastRow; row++)
        {
            for (int column = FoliageField.FindCell(_from.X - reach); column <= lastColumn; column++)
            {
                ReadOnlySpan<FieldCopy> copies = field.Get(column, row);
                for (int i = 0; i < copies.Length; i++)
                {
                    Vector3 place = FindFoot(in copies[i], column, row);
                    Vector3 across = place - _from;
                    float x = Vector3.Dot(across, right);
                    float z = Vector3.Dot(across, away);
                    bool isInside = x >= MathF.Min(wide, 0) && x <= MathF.Max(wide, 0) && z >= MathF.Min(deep, 0) && z <= MathF.Max(deep, 0);
                    if (isInside && FindPicked(place) < 0)
                    {
                        PickedPlant plant = default;
                        plant.Place = place;
                        plant.Copy = copies[i];
                        _picked.Add(plant);
                    }
                }
            }
        }
    }

    private Vector3 FindFoot(in FieldCopy copy, int column, int row)
    {
        float x = copy.GetX(column);
        float z = copy.GetZ(row);
        float height = copy.Height;
        if (!copy.IsOnBody)
        {
            height = _mode!.GetHeight(x, z, height);
        }

        return new Vector3(x, height, z);
    }

    // The plant whose stem is nearest to the pointer on the screen.
    private bool TryPick(Vector3 point, out PickedPlant picked)
    {
        picked = default;
        FoliageField? field = _mode!.Plants.Field;
        FoliageExtension? extension = _mode.Plants.Extension;
        if (field is null || extension is null)
        {
            return false;
        }

        SceneEntity? entity = _mode.Plants.FindEntity();
        PlantRule[] palette = _mode.Plants.GetRules(entity);
        float[] heights = new float[palette.Length];
        for (int i = 0; i < palette.Length; i++)
        {
            heights[i] = extension.Brush.FindHeight(in palette[i]);
        }

        float least = PickPixels;
        for (int row = FoliageField.FindCell(point.Z - PickReach); row <= FoliageField.FindCell(point.Z + PickReach); row++)
        {
            for (int column = FoliageField.FindCell(point.X - PickReach); column <= FoliageField.FindCell(point.X + PickReach); column++)
            {
                ReadOnlySpan<FieldCopy> copies = field.Get(column, row);
                for (int i = 0; i < copies.Length; i++)
                {
                    FieldCopy copy = copies[i];
                    if (copy.Entry >= heights.Length)
                    {
                        continue;
                    }

                    Vector3 foot = FindFoot(in copy, column, row);
                    Vector3 top = foot + (Vector3.UnitY * heights[copy.Entry] * copy.GetScale());
                    float distance = _mode.MeasurePixels(foot, top, out _);
                    if (distance < least)
                    {
                        least = distance;
                        picked.Place = foot;
                        picked.Copy = copy;
                    }
                }
            }
        }

        return least < PickPixels;
    }
}
