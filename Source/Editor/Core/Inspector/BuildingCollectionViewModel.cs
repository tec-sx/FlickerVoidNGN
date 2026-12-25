using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A named set of plan parts with one selected detail area and no generic list mutations.</summary>
public sealed partial class BuildingCollectionViewModel : ObservableObject
{
    internal BuildingCollectionViewModel(string title, string icon, JsonFieldValue? list, FindContentFiles files,
        List<FieldViewModel> fields)
    {
        Title = title;
        Icon = icon;
        List<BuildingPartViewModel> parts = new List<BuildingPartViewModel>();
        if (list is not null)
        {
            foreach (JsonFieldValue item in list.GetItems())
            {
                BuildingPartViewModel part = new BuildingPartViewModel(item, files, fields);
                parts.Add(part);
            }
        }

        Items = parts;
        if (parts.Count > 0)
        {
            Selected = parts[0];
        }
    }

    public string Title { get; }
    public string Icon { get; }
    public IReadOnlyList<BuildingPartViewModel> Items { get; }

    [ObservableProperty]
    public partial BuildingPartViewModel? Selected { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }
}
