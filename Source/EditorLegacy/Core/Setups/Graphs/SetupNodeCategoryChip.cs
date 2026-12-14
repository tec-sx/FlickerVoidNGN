using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>A category chip of the Nodes dock: its name, how many node types it has, and whether the dock lists them.</summary>
public sealed partial class SetupNodeCategoryChip(SetupNodeCategory category, int count) : ObservableObject
{
    public SetupNodeCategory Category { get; } = category;

    public string Name => Category.ToString();

    public int Count { get; } = count;

    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}
