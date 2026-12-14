using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>A timeline open in a tab over the Timelines view's lanes, marked while its edits are unsaved.</summary>
public sealed partial class TimelineTab(string name) : ObservableObject
{
    [ObservableProperty]
    public partial string Name { get; set; } = name;

    [ObservableProperty]
    public partial bool IsUnsaved { get; set; }

    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}
