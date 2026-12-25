using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Water;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A body of water: the rows its shape has and no others; its points are counted here and shaped in Landscape.</summary>
public sealed class WaterViewModel : ObservableObject
{
    private static readonly string[] _river = new string[] { "look", "carve", "bank", "sound" };
    private static readonly string[] _lake = new string[] { "look", "carve", "depth", "bank", "heading", "sound" };
    private static readonly string[] _sea = new string[] { "look", "heading", "shore", "sound" };

    private readonly SceneEntity _entity;
    private readonly string _pointsField;

    private WaterViewModel(SceneEntity entity, string shape, string pointsField, IReadOnlyList<FieldViewModel> rows)
    {
        _entity = entity;
        _pointsField = pointsField;
        Shape = DisplayNames.FromIdentifier(shape);
        Rows = rows;
    }

    public string Shape { get; }

    public IReadOnlyList<FieldViewModel> Rows { get; }

    public bool HasPoints
    {
        get { return _pointsField.Length > 0; }
    }

    public string PointsText
    {
        get
        {
            JsonObject? row = _entity.Entry[WaterTool.RowKind] as JsonObject;
            JsonArray? points = null;
            if (row is not null && HasPoints)
            {
                points = row[_pointsField] as JsonArray;
            }

            if (points is null)
            {
                return "0";
            }

            return points.Count.ToString();
        }
    }

    public string Summary
    {
        get
        {
            if (!HasPoints)
            {
                return Shape;
            }

            return Shape + ", " + PointsText + " points";
        }
    }

    internal static WaterViewModel Create(SceneEntity entity, Dictionary<string, FieldViewModel> fields)
    {
        // The entity's own row says it even while the game has no such water, as when it left the row out.
        string shape = "river";
        JsonNode? value = null;
        JsonObject? row = entity.Entry[WaterTool.RowKind] as JsonObject;
        if (row is not null)
        {
            value = row["shape"];
        }

        if (value is not null)
        {
            shape = value.GetValue<string>();
        }

        string pointsField = "points";
        string[] names = _river;
        if (string.Equals(shape, "lake", StringComparison.OrdinalIgnoreCase))
        {
            pointsField = "outline";
            names = _lake;
        }
        else if (string.Equals(shape, "sea", StringComparison.OrdinalIgnoreCase))
        {
            pointsField = string.Empty;
            names = _sea;
        }

        List<FieldViewModel> rows = new List<FieldViewModel>();
        for (int i = 0; i < names.Length; i++)
        {
            FieldViewModel? field;
            if (fields.TryGetValue(names[i], out field))
            {
                rows.Add(field);
            }
        }

        return new WaterViewModel(entity, shape, pointsField, rows);
    }

    /// <summary>Counts the points again after an edit.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(PointsText));
        OnPropertyChanged(nameof(Summary));
    }
}
