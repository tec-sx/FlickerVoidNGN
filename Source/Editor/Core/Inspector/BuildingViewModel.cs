using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A building's dimensions and the storey whose parts the inspector is showing.</summary>
public sealed partial class BuildingViewModel : ObservableObject
{
    internal BuildingViewModel(EditorScene scene, SceneEntity entity, JsonFieldValue building, FindContentFiles files,
        List<FieldViewModel> fields)
    {
        List<BuildingStoreyViewModel> storeys = new List<BuildingStoreyViewModel>();
        List<FieldViewModel> common = new List<FieldViewModel>();
        List<FieldViewModel> advanced = new List<FieldViewModel>();
        foreach (JsonFieldValue child in building.GetChildren())
        {
            if (child.Key == "storeys")
            {
                foreach (JsonFieldValue row in child.GetItems())
                {
                    BuildingStoreyViewModel storey = new BuildingStoreyViewModel(scene, entity, storeys.Count, row, files, fields);
                    storeys.Add(storey);
                }

                continue;
            }

            FieldViewModel field = FieldFactory.Create(child, files);
            fields.Add(field);
            if (child.Key == "wall" || child.Key == "floor")
            {
                field.Unit = "m";
                common.Add(field);
            }
            else if (child.Key == "material")
            {
                common.Add(field);
            }
            else
            {
                advanced.Add(field);
            }
        }

        Dimensions = common;
        Advanced = advanced;
        Storeys = storeys;
        if (storeys.Count > 0)
        {
            Selected = storeys[0];
        }
    }

    public IReadOnlyList<FieldViewModel> Dimensions { get; }
    public IReadOnlyList<FieldViewModel> Advanced { get; }
    public IReadOnlyList<BuildingStoreyViewModel> Storeys { get; }

    [ObservableProperty]
    public partial BuildingStoreyViewModel? Selected { get; set; }

    internal bool Matches(string text)
    {
        if ("Storeys".Contains(text, StringComparison.OrdinalIgnoreCase) || "Corners".Contains(text, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (BuildingStoreyViewModel storey in Storeys)
        {
            if (storey.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            foreach (BuildingCollectionViewModel part in storey.Parts)
            {
                if (part.Title.Contains(text, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal void Refresh()
    {
        foreach (BuildingStoreyViewModel storey in Storeys)
        {
            foreach (BuildingCornerViewModel corner in storey.Corners)
            {
                corner.Refresh();
            }
        }
    }

    internal static FieldViewModel MakeField(JsonFieldValue value, FindContentFiles files)
    {
        switch (value.Key)
        {
            case "id":
            case "from":
            case "to":
            case "wall":
            case "fitting":
            case "corners":
                ReadOnlyFieldViewModel reference = new ReadOnlyFieldViewModel(value);
                reference.Refresh();
                return reference;
        }

        FieldViewModel field = FieldFactory.Create(value, files);
        switch (value.Key)
        {
            case "height":
            case "level":
            case "x":
            case "z":
            case "width":
            case "thickness":
            case "bulge":
            case "along":
            case "lift":
            case "size":
            case "cornerPillarSize":
                field.Unit = "m";
                break;
        }

        return field;
    }
}
