using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Landscape;

/// <summary>What the road and the area share: the rows of their panel over the shape in hand.</summary>
public abstract class TerrainShapeTool : LandscapePointsTool
{
    private readonly TerrainShapeSettings _settings;
    private readonly LayerChoices _layers = new LayerChoices();

    protected TerrainShapeTool(bool isRoad)
    {
        _settings = new TerrainShapeSettings(this, isRoad);
    }

    public TerrainShapeSettings Settings
    {
        get { return _settings; }
    }

    public override object? Panel
    {
        get { return _settings; }
    }

    public string Title
    {
        get
        {
            if (Entity is null)
            {
                return "New " + ShapeName.ToLowerInvariant();
            }

            return Entity.Name;
        }
    }

    public string PointsText
    {
        get
        {
            return DescribePoints();
        }
    }

    public double Lift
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

    public IReadOnlyList<string> Layers
    {
        get { return _layers.Find(Mode.Ground.Table, _settings.LayerName); }
    }

    public override string? FindProblem(LandscapeMode mode)
    {
        return TerrainTools.FindProblem(mode);
    }

    public double Read(string field, double otherwise)
    {
        return ReadNumber(field, otherwise);
    }

    public void Write(string field, double value)
    {
        WriteField(field, value);
    }

    public string ReadText(string field, string otherwise)
    {
        JsonNode? value = ReadField(field);
        if (value is null)
        {
            return otherwise;
        }

        return value.GetValue<string>();
    }

    public void WriteText(string field, string value)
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

    protected override void Told()
    {
        _settings.Tell();
    }

    /// <summary>What the road and the area both start with.</summary>
    protected JsonObject CreateCommon()
    {
        JsonObject row = new JsonObject();
        row["bank"] = _settings.Bank;
        row["mode"] = _settings.ModeName;
        row["layer"] = _settings.LayerName;
        return row;
    }
}
