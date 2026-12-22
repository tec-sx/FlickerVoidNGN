using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A plan corner whose two coordinates move through Architect's wall and opening constraints.</summary>
public sealed class BuildingCornerViewModel : ObservableObject
{
    private readonly EditorScene _scene;
    private readonly SceneEntity _entity;
    private readonly int _storey;
    private readonly int _index;
    private readonly JsonFieldValue _item;
    private double _x;
    private double _z;

    internal BuildingCornerViewModel(EditorScene scene, SceneEntity entity, int storey, int index, JsonFieldValue item,
        FindContentFiles files, List<FieldViewModel> fields)
    {
        _scene = scene;
        _entity = entity;
        _storey = storey;
        _index = index;
        _item = item;
        JsonObject? row = item.Get() as JsonObject;
        JsonValue? identity = row?["id"] as JsonValue;
        int id;
        if (identity is not null && identity.TryGetValue(out id))
        {
            Id = id;
        }

        List<FieldViewModel> advanced = new List<FieldViewModel>();
        foreach (JsonFieldValue child in item.GetChildren())
        {
            if (child.Key != "id" && child.Key != "x" && child.Key != "z")
            {
                FieldViewModel field = BuildingViewModel.MakeField(child, files);
                advanced.Add(field);
                fields.Add(field);
            }
        }

        Advanced = advanced;
        Refresh();
    }

    public int? Id { get; }
    public IReadOnlyList<FieldViewModel> Advanced { get; }

    public double X
    {
        get { return _x; }
        set { Move(true, value); }
    }

    public double Z
    {
        get { return _z; }
        set { Move(false, value); }
    }

    internal void Refresh()
    {
        JsonObject? row = _item.Get() as JsonObject;
        double x = ReadNumber(row?["x"]);
        double z = ReadNumber(row?["z"]);
        SetProperty(ref _x, x, nameof(X));
        SetProperty(ref _z, z, nameof(Z));
    }

    private static double ReadNumber(JsonNode? node)
    {
        JsonValue? number = node as JsonValue;
        double value;
        if (number is not null && number.TryGetValue(out value))
        {
            return value;
        }

        return 0;
    }

    private void Move(bool horizontal, double value)
    {
        JsonObject? row = _scene.GetComponent(_entity, "building") as JsonObject;
        if (row is null || !Id.HasValue || !float.IsFinite((float)value))
        {
            return;
        }

        string text = row.ToJsonString();
        string problem;
        BuildingPlan? plan = ArchitectMode.ReadPlan(text, out problem);
        if (plan is null || _storey >= plan.Storeys.Count)
        {
            return;
        }

        PlanStorey storey = plan.Storeys[_storey];
        if (_index >= storey.Corners.Count || storey.Corners[_index].Id != Id.Value)
        {
            return;
        }

        PlanCorner corner = storey.Corners[_index];
        float before = horizontal ? corner.X : corner.Z;
        Vector2 point = new Vector2(corner.X, corner.Z);
        if (horizontal)
        {
            point.X = (float)value;
        }
        else
        {
            point.Y = (float)value;
        }

        float clearance = plan.Wall / 2 + PlanEdits.EndClearance;
        PlanEdits.MoveCorner(storey, corner.Id, point, clearance);
        float moved = horizontal ? corner.X : corner.Z;
        if (before != moved)
        {
            // Patch the held row, not a reserialized plan: game extensions can live at every depth.
            JsonNode updated = row.DeepClone();
            JsonNode floor = updated["storeys"]![_storey]!;
            string axis = horizontal ? "x" : "z";
            floor["corners"]![_index]![axis] = RoundTrip(moved);
            for (int i = 0; i < storey.Openings.Count; i++)
            {
                JsonNode opening = floor["openings"]![i]!;
                double along = ReadNumber(opening["along"]);
                if ((float)along != storey.Openings[i].Along)
                {
                    opening["along"] = RoundTrip(storey.Openings[i].Along);
                }
            }

            _scene.SetComponent(_entity, "building", updated);
        }

        Refresh();
    }

    private static double RoundTrip(float value)
    {
        string text = value.ToString("R", CultureInfo.InvariantCulture);
        return double.Parse(text, CultureInfo.InvariantCulture);
    }
}
