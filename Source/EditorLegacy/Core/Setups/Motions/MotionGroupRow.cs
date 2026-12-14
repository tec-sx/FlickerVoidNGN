using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Core.Setups.Motions;

/// <summary>A motion of the motion map's table, heading its entries from every map of the stack, folded or not.</summary>
public sealed partial class MotionGroupRow(string name, IReadOnlyList<MotionEntryRow> entries) : ObservableObject
{
    public string Name { get; } = name;

    public IReadOnlyList<MotionEntryRow> Entries { get; } = entries;

    public int Count => Entries.Count;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;
}
