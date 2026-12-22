using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Core.Inspector;

/// <summary>One storey's level and height, flat corner table and independently disclosed collections.</summary>
public sealed class BuildingStoreyViewModel : ObservableObject
{
    private static readonly PlanStorey Defaults = new PlanStorey();

    private readonly string _defaultName;
    private readonly TextFieldViewModel? _name;

    internal BuildingStoreyViewModel(EditorScene scene, SceneEntity entity, int index, JsonFieldValue row,
        FindContentFiles files, List<FieldViewModel> fields)
    {
        _defaultName = "Storey " + (index + 1).ToString(CultureInfo.InvariantCulture);
        JsonObject fallback = new JsonObject();
        fallback["level"] = (double)Defaults.Level;
        fallback["height"] = (double)Defaults.Height;
        string[] path = new string[] { "storeys", row.Key };
        JsonFieldValue storey = new JsonFieldValue(scene, entity, "building", path, fallback);
        List<BuildingCornerViewModel> corners = new List<BuildingCornerViewModel>();
        List<FieldViewModel> advanced = new List<FieldViewModel>();
        Dictionary<string, JsonFieldValue> lists = new Dictionary<string, JsonFieldValue>();
        foreach (JsonFieldValue child in storey.GetChildren())
        {
            switch (child.Key)
            {
                case "corners":
                    foreach (JsonFieldValue item in child.GetItems())
                    {
                        BuildingCornerViewModel corner = new BuildingCornerViewModel(scene, entity, index, corners.Count, item, files, fields);
                        corners.Add(corner);
                    }

                    continue;
                case "walls":
                case "openings":
                case "rooms":
                case "pillars":
                    lists.Add(child.Key, child);
                    continue;
            }

            FieldViewModel field = BuildingViewModel.MakeField(child, files);
            fields.Add(field);
            if (child.Key == "level" && field is NumberFieldViewModel)
            {
                Level = (NumberFieldViewModel)field;
                field.PropertyChanged += DetailsChanged;
            }
            else if (child.Key == "height" && field is NumberFieldViewModel)
            {
                Height = (NumberFieldViewModel)field;
                field.PropertyChanged += DetailsChanged;
            }
            else
            {
                if (child.Key == "name")
                {
                    _name = field as TextFieldViewModel;
                    field.PropertyChanged += DetailsChanged;
                }

                advanced.Add(field);
            }
        }

        Advanced = advanced;
        Corners = corners;
        JsonFieldValue? walls = lists.GetValueOrDefault("walls");
        JsonFieldValue? openings = lists.GetValueOrDefault("openings");
        JsonFieldValue? rooms = lists.GetValueOrDefault("rooms");
        JsonFieldValue? pillars = lists.GetValueOrDefault("pillars");
        Parts = new BuildingCollectionViewModel[]
        {
            new BuildingCollectionViewModel("Walls", "Walls", walls, files, fields),
            new BuildingCollectionViewModel("Openings", "Door", openings, files, fields),
            new BuildingCollectionViewModel("Rooms", "Room", rooms, files, fields),
            new BuildingCollectionViewModel("Pillars", "Pillar", pillars, files, fields)
        };
    }

    public string Name
    {
        get
        {
            if (_name is not null && !string.IsNullOrWhiteSpace(_name.Value))
            {
                return _name.Value;
            }

            return _defaultName;
        }
    }

    public string Summary
    {
        get
        {
            if (Level is null || Height is null)
            {
                return Name;
            }

            string level = Level.Value.ToString("0.###", CultureInfo.InvariantCulture);
            string height = Height.Value.ToString("0.###", CultureInfo.InvariantCulture);
            return Name + " · Level " + level + " m · Height " + height + " m";
        }
    }

    public NumberFieldViewModel? Level { get; }
    public NumberFieldViewModel? Height { get; }
    public IReadOnlyList<FieldViewModel> Advanced { get; }
    public IReadOnlyList<BuildingCornerViewModel> Corners { get; }
    public IReadOnlyList<BuildingCollectionViewModel> Parts { get; }

    private void DetailsChanged(object? sender, PropertyChangedEventArgs change)
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Summary));
    }
}
