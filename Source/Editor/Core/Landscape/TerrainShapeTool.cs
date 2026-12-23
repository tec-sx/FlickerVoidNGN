using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Extensions.Terrain;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Landscape;

/// <summary>What the road and the area share: the rows of their panel over the shape in hand.</summary>
public abstract class TerrainShapeTool : LandscapePointsTool
{
    private static readonly string[] _noLayers = new string[] { "None" };

    private readonly TerrainShapeSettings _settings;
    private List<string> _layers = new List<string>();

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
            if (Points.Count == 0)
            {
                return "click to start";
            }

            if (Entity is null)
            {
                return "lays with " + LeastPoints + " points";
            }

            return Points.Count + " points";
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
        get
        {
            TerrainTable? table = Mode.Ground.Table;
            if (table is null)
            {
                return _noLayers;
            }

            if (!IsSame(table.LayerNames))
            {
                _layers = new List<string>();
                _layers.Add(_noLayers[0]);
                _layers.AddRange(table.LayerNames);
            }

            return _layers;
        }
    }

    // The list stays the same object while the names do, or the field that shows it would forget its choice.
    private bool IsSame(ReadOnlySpan<string> names)
    {
        if (_layers.Count != names.Length + 1)
        {
            return false;
        }

        for (int i = 0; i < names.Length; i++)
        {
            if (!string.Equals(names[i], _layers[i + 1], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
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
        JsonObject? row = Row;
        if (row is null || row[field] is null)
        {
            return otherwise;
        }

        return row[field]!.GetValue<string>();
    }

    public void WriteText(string field, string value)
    {
        WriteField(field, value);
    }

    public bool ReadSwitch(string field, bool otherwise)
    {
        JsonObject? row = Row;
        if (row is null || row[field] is null)
        {
            return otherwise;
        }

        return row[field]!.GetValue<bool>();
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
