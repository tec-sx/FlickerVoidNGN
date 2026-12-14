using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>A folder of the Timelines dock: the timelines whose names start with its name and a dot (<c>Use</c> for <c>Use.Door</c>).</summary>
public sealed partial class TimelineFolderRow(string name, IReadOnlyList<TimelineListItem> items, bool isExpanded) : ObservableObject
{
    public string Name => name;

    public IReadOnlyList<TimelineListItem> Items => items;

    public string Count => items.Count.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = isExpanded;
}
