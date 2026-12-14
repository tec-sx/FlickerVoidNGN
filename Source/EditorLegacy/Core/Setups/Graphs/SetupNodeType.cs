using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>A node type in the Nodes dock: its <c>$type</c>, its look, and how many nodes of it the graph has.</summary>
public sealed partial class SetupNodeType(string type, SetupNodeLook look) : ObservableObject
{
    public string Type { get; } = type;

    public SetupNodeLook Look { get; } = look;

    public string Title => Look.Title;

    public string Icon => Look.Icon;

    public SetupNodeCategory Category => Look.Category;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText))]
    public partial int Count { get; set; }

    public string CountText => Count == 0 ? "" : $"{Count} in the graph";

    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}
