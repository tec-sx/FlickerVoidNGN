using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Buildings;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Game;
using Straylight.Extensions.Water;
using Straylight.Extensions.Water.Looks;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Water;

/// <summary>
/// What River, Lake and Sea share: the row <c>water</c> of one shape, the rows of their panel over it, the looks to choose from, and,
/// for still water, its level with the arrow in its middle that drags it.
/// </summary>
public abstract class WaterTool : LandscapePointsTool
{
    public const string RowKind = "water";

    private const float LevelPixels = 34;
    private const float TipPixels = 9;
    private const float LevelReach = 12;

    private readonly WaterToolSettings _settings;
    private List<WaterLookSwatch> _looks = new List<WaterLookSwatch>();
    private float _pressedLevel;
    private float _pressedHeight;

    protected WaterTool(WaterShapeType shape, string defaultLook)
    {
        Shape = shape;
        _settings = new WaterToolSettings(this, defaultLook);
    }

    public WaterShapeType Shape { get; }

    /// <summary>The shape as a row has it.</summary>
    protected abstract string ShapeWord { get; }

    public WaterToolSettings Settings
    {
        get { return _settings; }
    }

    public override object? Panel
    {
        get { return _settings; }
    }

    public override string Kind
    {
        get { return RowKind; }
    }

    protected override bool IsDraped
    {
        get { return false; }
    }

    protected override string ShapeName
    {
        get { return Name; }
    }

    public string Title
    {
        get
        {
            if (Entity is null)
            {
                return "New " + ShapeWord;
            }

            return Entity.Name;
        }
    }

    public virtual string PointsText
    {
        get { return DescribePoints(); }
    }

    /// <summary>The height still water stands at, in the world.</summary>
    public float Level
    {
        get
        {
            if (Entity is null)
            {
                return 0;
            }

            Transform place = Mode.Scene.GetWorldTransform(Entity);
            return place.Position.Y;
        }
    }

    /// <summary>The looks of the game's content by their names, the shape's own first among them ringed.</summary>
    public IReadOnlyList<WaterLookSwatch> Looks
    {
        get { return _looks; }
    }

    public string LookPath
    {
        get
        {
            JsonNode? look = ReadField("look");
            if (look is null)
            {
                return _settings.NewLook;
            }

            return look.GetValue<string>();
        }
    }

    public override bool Edits(SceneEntity entity)
    {
        JsonObject? row = entity.Entry[RowKind] as JsonObject;
        if (row is null)
        {
            return false;
        }

        string shape = "river";
        JsonNode? written = row["shape"];
        if (written is not null)
        {
            shape = written.GetValue<string>();
        }

        return string.Equals(shape, ShapeWord, StringComparison.Ordinal);
    }

    public override string? FindProblem(LandscapeMode mode)
    {
        if (FindExtension(mode) is null)
        {
            return "The game has no Water extension: add it to its modules, then compile.";
        }

        return null;
    }

    public override void Chosen(LandscapeMode mode)
    {
        base.Chosen(mode);
        FindLooks();
        Told();
    }

    /// <summary>Gives the water in hand the look, or the next one while there is none.</summary>
    public void ChooseLook(string path)
    {
        _settings.NewLook = path;
        WriteField("look", path);
        Told();
    }

    public double Read(string field, double otherwise)
    {
        return ReadNumber(field, otherwise);
    }

    public void Write(string field, double value)
    {
        WriteField(field, value);
    }

    public bool ReadSwitch(string field, bool otherwise)
    {
        JsonNode? value = ReadField(field);
        if (value is null)
        {
            return otherwise;
        }

        return value.GetValue<bool>();
    }

    public void WriteSwitch(string field, bool value)
    {
        WriteField(field, value);
    }

    /// <summary>Moves still water up or down.</summary>
    public virtual void SetLevel(float level)
    {
        if (Entity is not null)
        {
            Transform place = Mode.Scene.GetWorldTransform(Entity);
            place.Position.Y = (float)Round(level);
            Mode.Scene.SetWorldTransform(Entity, in place);
        }
    }

    /// <summary>What the viewport says at the marks, such as the height of still water.</summary>
    public override void CollectLabels(List<ArchitectLabel> labels)
    {
        Vector3 middle;
        if (TryFindMiddle(out middle))
        {
            middle.Y += Mode.GetPixel(middle) * (LevelPixels + TipPixels);
            PlanLabelKind kind = PlanLabelKind.Dimension;
            if (Held == LandscapeHandleType.Level)
            {
                kind = PlanLabelKind.Drag;
            }

            labels.Add(new ArchitectLabel(middle, Level.ToString("0.00") + " m", string.Empty, kind));
        }
    }

    /// <summary>The middle of still water at its level; false for a river, and while there is none in hand.</summary>
    protected virtual bool TryFindMiddle(out Vector3 middle)
    {
        middle = default;
        return false;
    }

    /// <summary>Begins a drag of the level where the pointer is.</summary>
    protected void HoldLevel(Vector3 middle)
    {
        _pressedLevel = middle.Y;
        Mode.TryPickHeight(middle, out _pressedHeight);
    }

    protected override LandscapeHandleType FindHandle(ref int point, ref float least)
    {
        LandscapeHandleType found = base.FindHandle(ref point, ref least);
        Vector3 middle;
        if (found != LandscapeHandleType.None || !TryFindMiddle(out middle))
        {
            return found;
        }

        Vector3 up = Vector3.UnitY * (Mode.GetPixel(middle) * (LevelPixels + TipPixels));
        if (Mode.MeasurePixels(middle - up, middle + up, out _) < LevelReach)
        {
            return LandscapeHandleType.Level;
        }

        return LandscapeHandleType.None;
    }

    public override void PointerPressed(in LandscapeBrush brush)
    {
        base.PointerPressed(in brush);
        Vector3 middle;
        if (Held == LandscapeHandleType.Level && TryFindMiddle(out middle))
        {
            HoldLevel(middle);
        }
    }

    protected override void Drag(LandscapeHandleType held, in LandscapeBrush brush)
    {
        Vector3 middle;
        if (held != LandscapeHandleType.Level)
        {
            base.Drag(held, in brush);
            return;
        }

        float height;
        if (TryFindMiddle(out middle) && Mode.TryPickHeight(middle, out height))
        {
            float level = (float)Round(_pressedLevel + height - _pressedHeight);
            if (level != Level)
            {
                SetLevel(level);
                Follow();
            }
        }
    }

    public override void Draw(OverlayBuilder overlay, in LandscapeBrush brush)
    {
        base.Draw(overlay, in brush);
        Vector3 middle;
        if (!TryFindMiddle(out middle))
        {
            return;
        }

        // A level square with an arrow up and down, always as large on the screen.
        float pixel = Mode.GetPixel(middle);
        Vector3 right = Vector3.UnitX * (LevelPixels * 0.6f * pixel);
        Vector3 away = Vector3.UnitZ * (LevelPixels * 0.6f * pixel);
        Vector3 up = Vector3.UnitY * (LevelPixels * pixel);
        Vector3 tip = Vector3.UnitY * (TipPixels * pixel);
        ReadOnlySpan<Vector3> square = stackalloc Vector3[4] { middle - right - away, middle + right - away, middle + right + away, middle - right + away };
        Vector4 fill = LandscapeMarks.Hot;
        fill.W = 0.22f;
        overlay.AddFill(square, fill);
        overlay.AddLoop(square, LandscapeMarks.Hot, OverlayLines.Bold);
        overlay.AddLine(middle - up, middle + up, LandscapeMarks.Hot, OverlayLines.Handle);
        overlay.AddCone(middle + up, middle + up + tip, 5, LandscapeMarks.Hot);
        overlay.AddCone(middle - up, middle - up - tip, 5, LandscapeMarks.Hot);
    }

    protected override void Told()
    {
        RingLook();
        _settings.Tell();
    }

    /// <summary>What every new body of water starts with.</summary>
    protected override JsonObject CreateRow()
    {
        JsonObject row = new JsonObject();
        row["shape"] = ShapeWord;
        row["look"] = _settings.NewLook;
        return row;
    }

    private void FindLooks()
    {
        WaterExtension? extension = FindExtension(Mode);
        List<WaterLookSwatch> looks = new List<WaterLookSwatch>();
        if (extension is not null)
        {
            string[] paths = Mode.Scene.Game.Engine.Resources.List(string.Empty, "*" + WaterLook.Extension);
            string chosen = LookPath;
            for (int i = 0; i < paths.Length; i++)
            {
                WaterLook look = extension.Looks.Find(paths[i]);
                bool isChosen = string.Equals(paths[i], chosen, StringComparison.OrdinalIgnoreCase);
                looks.Add(new WaterLookSwatch(ChooseLook, look, isChosen));
            }
        }

        _looks = looks;
    }

    // Another shape may have been taken, or its row changed.
    private void RingLook()
    {
        string chosen = LookPath;
        for (int i = 0; i < _looks.Count; i++)
        {
            _looks[i].IsChosen = string.Equals(_looks[i].Path, chosen, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static WaterExtension? FindExtension(LandscapeMode mode)
    {
        WaterExtension? extension;
        mode.Scene.Game.Modules.TryGet(out extension);
        return extension;
    }
}
