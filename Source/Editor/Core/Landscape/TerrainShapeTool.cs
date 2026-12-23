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
                return "Click the ground to start one, or select one in the view.";
            }

            if (Entity is null)
            {
                int left = LeastPoints - Points.Count;
                if (left == 1)
                {
                    return "Click once more to lay it.";
                }

                return "Click " + left + " more points to lay it.";
            }

            return Points.Count + " points. Click adds one, a drag moves one, Delete takes one away. Esc ends it.";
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

            List<string> layers = new List<string>();
            layers.Add(_noLayers[0]);
            layers.AddRange(table.LayerNames);
            return layers;
        }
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
