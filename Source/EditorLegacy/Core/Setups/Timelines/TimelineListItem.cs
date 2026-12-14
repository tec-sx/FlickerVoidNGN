using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>A timeline in the Timelines dock: its name, its length or <c>hold</c>, and whether it is the one shown.</summary>
public sealed partial class TimelineListItem(string name, string detail) : ObservableObject
{
    public string Name => name;

    public string Detail => detail;

    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}
